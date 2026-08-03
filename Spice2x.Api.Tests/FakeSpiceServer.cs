using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Spice2x.Api.Tests;

/// <summary>A request as received on the wire by the fake server.</summary>
public sealed record WireRequest(long Id, string Module, string Function, object?[] Params);

/// <summary>A response the fake server will send back.</summary>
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

/// <summary>
/// An in-proc spice2x API server speaking the real wire protocol (JSON + NUL framing,
/// optional streaming RC4). Records every request for assertions and replies via a handler.
/// </summary>
public sealed class FakeSpiceServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly Func<WireRequest, WireResponse> _handler;
    private readonly string? _password;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loop;
    private readonly List<WireRequest> _requests = new();
    private readonly List<string> _rawJson = new();
    private readonly object _gate = new();

    public FakeSpiceServer(Func<WireRequest, WireResponse> handler, string? password = null)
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

    public string LastRawJson => _rawJson.Count == 0 ? throw new InvalidOperationException("no request received") : _rawJson[^1];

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
            {
                _requests.Add(req);
                _rawJson.Add(json);
            }

                var response = _handler(req);
                response.Id = req.Id;

                byte[] payload = Encoding.UTF8.GetBytes(response.ToJson());
                byte[] wire = new byte[payload.Length + 1];
                Buffer.BlockCopy(payload, 0, wire, 0, payload.Length);
                if (cipher is not null)
                    cipher.Xor(wire);

                await stream.WriteAsync(wire, ct);
                await stream.FlushAsync(ct);
            }
        }
    }

    private static object? ToObject(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Number => e.TryGetInt64(out var l) ? l
            : e.TryGetUInt64(out var ul) ? ul
            : e.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.String => e.GetString(),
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