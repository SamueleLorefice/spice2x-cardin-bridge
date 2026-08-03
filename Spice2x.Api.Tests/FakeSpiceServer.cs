using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Spice2x.Api.Tests;

/// <summary>A request as received on the wire by the fake server.</summary>
public sealed record WireRequest(long Id, string Module, string Function, object?[] Params);

/// <summary>A structured response the fake server will serialize back.</summary>
public sealed class WireResponse
{
    public long Id { get; set; }
    public List<string> Errors { get; } = new();
    public object?[]? Data { get; set; }

    public string ToJson()
    {
        return JsonSerializer.Serialize(new
        {
            id = Id,
            errors = Errors,
            data = Data ?? Array.Empty<object?>(),
        });
    }
}

/// <summary>Sentinels a handler may return to control the wire behavior beyond normal replies.</summary>
public static class FakeWire
{
    /// <summary>Close the connection without sending any response.</summary>
    public static readonly object Close = new();

    /// <summary>Abort the connection with a TCP reset (no graceful close).</summary>
    public static readonly object Reset = new();
}

/// <summary>
/// An in-proc spice2x API server speaking the real wire protocol (JSON + NUL framing,
/// optional streaming RC4). Records every request for assertions and replies via a handler.
/// A handler may return a <see cref="WireResponse"/>, a raw JSON <see cref="string"/>,
/// <see cref="FakeWire.Close"/> or <see cref="FakeWire.Reset"/>.
/// </summary>
public sealed class FakeSpiceServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly Func<WireRequest, object?> _handler;
    private readonly string? _password;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loop;
    private readonly List<WireRequest> _requests = new();
    private readonly object _gate = new();

    public FakeSpiceServer(Func<WireRequest, object?> handler, string? password = null)
    {
        _handler = handler;
        _password = string.IsNullOrEmpty(password) ? null : password;
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _loop = Task.Run(AcceptLoop);
    }

    public int Port { get; }

    public IReadOnlyList<WireRequest> Requests
    {
        get
        {
            lock (_gate)
                return _requests.ToArray();
        }
    }

    public WireRequest LastRequest => Requests.Count == 0 ? throw new InvalidOperationException("no request received") : Requests[^1];

    private async Task AcceptLoop()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                var client = await _listener.AcceptTcpClientAsync(_cts.Token);
                _ = Task.Run(() => HandleAsync(client, _cts.Token));
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task HandleAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        using (var stream = client.GetStream())
        {
            var cipher = _password is null ? null : new TestRc4(System.Text.Encoding.UTF8.GetBytes(_password));

            // Serve multiple requests per connection; the RC4 keystream persists across
            // frames on the same connection, exactly like the real spice2x API.
            while (!ct.IsCancellationRequested)
            {
                // Read the frame until the 0x00 terminator. With a password the bytes are
                // encrypted, so each byte is decrypted as it is read and the *decrypted*
                // value is checked for the terminator (matching the reference client).
                var frame = new List<byte>();
                int b;
                while (true)
                {
                    b = stream.ReadByte();
                    if (b < 0)
                        return; // client closed the connection
                    byte value = (byte)b;
                    if (cipher is not null)
                        value ^= cipher.Next();
                    frame.Add(value);
                    if (value == 0)
                        break;
                }

                byte[] body = frame.ToArray();
                // body is already decrypted; strip the terminator.
                if (body.Length == 0 || body[^1] != 0)
                    return;
                body = body[..^1];

                string json = Encoding.UTF8.GetString(body);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                var req = new WireRequest(
                    root.GetProperty("id").GetInt64(),
                    root.GetProperty("module").GetString() ?? "",
                    root.GetProperty("function").GetString() ?? "",
                    root.TryGetProperty("params", out var ps) && ps.ValueKind == JsonValueKind.Array
                        ? ps.EnumerateArray().Select(ToObject).ToArray()
                        : Array.Empty<object?>());

                lock (_gate)
                    _requests.Add(req);

                object? result = _handler(req);

                byte[] payload;
                string? sessionPassword = null;
                switch (result)
                {
                    case WireResponse response:
                        if (response.Id == 0)
                            response.Id = req.Id;
                        payload = Encoding.UTF8.GetBytes(response.ToJson());
                        if (req.Function == "session_refresh" && response.Data is { Length: > 0 } && response.Data[0] is string p)
                            sessionPassword = p;
                        break;
                    case string raw:
                        payload = Encoding.UTF8.GetBytes(raw);
                        break;
                    case null:
                        return; // close without responding
                    case object _ when ReferenceEquals(result, FakeWire.Close):
                        return;
                    case object _ when ReferenceEquals(result, FakeWire.Reset):
                        client.Client.LingerState = new LingerOption(true, 0);
                        client.Client.Shutdown(SocketShutdown.Both);
                        return;
                    default:
                        throw new InvalidOperationException($"unsupported handler result: {result.GetType()}");
                }

                byte[] wire = new byte[payload.Length + 1];
                Buffer.BlockCopy(payload, 0, wire, 0, payload.Length);
                if (cipher is not null)
                    cipher.Xor(wire);

                await stream.WriteAsync(wire, ct);
                await stream.FlushAsync(ct);

                // The session_refresh response is sent under the old key; afterwards both
                // sides switch to the new session password (matching the real protocol).
                if (sessionPassword is not null)
                    cipher = new TestRc4(System.Text.Encoding.UTF8.GetBytes(sessionPassword));
            }
        }
    }

    private static object? ToObject(JsonElement e) => e.ValueKind switch
    {
        // Each arm must be cast to object explicitly: the raw conditional would otherwise
        // unify long/ulong/double to double and box every number as a double.
        JsonValueKind.Number => e.TryGetInt64(out var l) ? (object)l
            : e.TryGetUInt64(out var ul) ? (object)ul
            : (object)e.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.String => e.GetString(),
        JsonValueKind.Array => e.EnumerateArray().Select(ToObject).ToArray(),
        JsonValueKind.Object => e.EnumerateObject().ToDictionary(p => p.Name, p => ToObject(p.Value)),
        _ => null,
    };

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _listener.Stop();
        try { await _loop; } catch { }
        _cts.Dispose();
    }
}