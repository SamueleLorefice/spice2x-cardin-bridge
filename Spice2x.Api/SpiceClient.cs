using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Spice2x.Api.Modules;
using Spice2x.Api.Protocol;

namespace Spice2x.Api;

/// <summary>
/// Thrown when the transport fails (cannot connect, connection lost, protocol error).
/// This is distinct from <see cref="SpiceApiException"/> which represents a server error
/// reported through the <c>errors</c> field.
/// </summary>
public sealed class SpiceConnectionException : Exception
{
    public SpiceConnectionException(string message) : base(message) { }
    public SpiceConnectionException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>
/// Client for the spice2x TCP/JSON API. Opens a persistent connection (reconnecting
/// automatically when lost) and exposes typed module accessors for every documented
/// API function.
/// </summary>
/// <remarks>
/// Every request is a UTF-8 JSON object <c>{id, module, function, params}</c> terminated by
/// a single <c>0x00</c> byte. When a password is supplied the whole frame (including the
/// terminator) is xored with a single stateful RC4 keystream that also decrypts the
/// response on the same connection.
/// </remarks>
public sealed class SpiceClient : IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
    };
    internal static JsonSerializerOptions JsonOptions => JsonOpts;

    private readonly string _host;
    private readonly int _port;
    private readonly string? _password;
    private readonly Func<string, int, CancellationToken, Task>? _connector;
    private readonly TimeSpan _connectTimeout;

    private TcpClient? _client;
    private NetworkStream? _stream;
    private SpiceRc4? _rc4;
    private long _nextId;

    private CardModule? _card;
    private CoinModule? _coin;
    private InfoModule? _info;
    private AnalogsModule? _analogs;
    private ButtonsModule? _buttons;
    private LightsModule? _lights;
    private TouchModule? _touch;
    private KeypadsModule? _keypads;
    private MemoryModule? _memory;
    private ControlModule? _control;
    private ResizeModule? _resize;
    private IidxModule? _iidx;

    /// <summary>Initializes a client. The server is contacted lazily on the first call.</summary>
    public SpiceClient(string host = "127.0.0.1", int port = 1337, string? password = null)
        : this(host, port, password, null, TimeSpan.FromSeconds(5))
    {
    }

    /// <summary>
    /// Test seam: lets tests control the connection establishment (and its timeout) so the
    /// connect-timeout path can be exercised deterministically.
    /// </summary>
    internal SpiceClient(
        string host,
        int port,
        string? password,
        Func<string, int, CancellationToken, Task>? connector,
        TimeSpan connectTimeout)
    {
        _host = host;
        _port = port;
        _password = password;
        _connector = connector;
        _connectTimeout = connectTimeout;
    }

    /// <summary>Card module (insert).</summary>
    public CardModule Card => _card ??= new CardModule(this);

    /// <summary>Coin module.</summary>
    public CoinModule Coin => _coin ??= new CoinModule(this);

    /// <summary>Info module (avs/launcher/memory).</summary>
    public InfoModule Info => _info ??= new InfoModule(this);

    /// <summary>Analogs module.</summary>
    public AnalogsModule Analogs => _analogs ??= new AnalogsModule(this);

    /// <summary>Buttons module.</summary>
    public ButtonsModule Buttons => _buttons ??= new ButtonsModule(this);

    /// <summary>Lights module.</summary>
    public LightsModule Lights => _lights ??= new LightsModule(this);

    /// <summary>Touch module.</summary>
    public TouchModule Touch => _touch ??= new TouchModule(this);

    /// <summary>Keypads module.</summary>
    public KeypadsModule Keypads => _keypads ??= new KeypadsModule(this);

    /// <summary>Memory module (requires a password).</summary>
    public MemoryModule Memory => _memory ??= new MemoryModule(this);

    /// <summary>Control module (requires a password for most calls).</summary>
    public ControlModule Control => _control ??= new ControlModule(this);

    /// <summary>Resize module.</summary>
    public ResizeModule Resize => _resize ??= new ResizeModule(this);

    /// <summary>IIDX modules.</summary>
    public IidxModule Iidx => _iidx ??= new IidxModule(this);

    /// <summary>
    /// Sends a JSON-RPC style request and returns the parsed response, throwing
    /// <see cref="SpiceApiException"/> when the server reports errors.
    /// </summary>
    public async Task<SpiceResponse> CallAsync(
        string module,
        string function,
        IReadOnlyList<object?>? args = null,
        CancellationToken ct = default)
    {
        await EnsureConnectedAsync(ct);

        long id = Interlocked.Increment(ref _nextId);
        object?[] paramArray = args is null ? Array.Empty<object?>() : args.ToArray();

        string json = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["id"] = id,
            ["module"] = module,
            ["function"] = function,
            ["params"] = paramArray,
        }, JsonOpts);

        byte[] utf8 = Encoding.UTF8.GetBytes(json);
        byte[] frame = new byte[utf8.Length + 1];
        Buffer.BlockCopy(utf8, 0, frame, 0, utf8.Length);

        if (_rc4 is not null)
            _rc4.Xor(frame);

        try
        {
            var stream = _stream!;
            await stream.WriteAsync(frame, ct);
            await stream.FlushAsync(ct);

            var data = new List<byte>();
            while (true)
            {
                int b = await ReadResponseByteAsync(ct);
                if (b < 0)
                    throw new SpiceConnectionException("connection closed by server while awaiting response");
                data.Add((byte)b);
                if (b == 0)
                    break;
            }

            if (data.Count <= 1)
                throw new SpiceConnectionException("server returned an empty response");

            data.RemoveAt(data.Count - 1); // strip the terminator
            string text = Encoding.UTF8.GetString(data.ToArray());

            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;

            var response = new SpiceResponse { Id = id };

            if (root.TryGetProperty("id", out var rid))
                response.Id = rid.GetInt64();

            if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Array)
            {
                var list = new List<string>();
                foreach (var e in errors.EnumerateArray())
                    if (e.ValueKind == JsonValueKind.String)
                        list.Add(e.GetString()!);
                response.Errors = list;
            }

            if (root.TryGetProperty("data", out var rdata) && rdata.ValueKind == JsonValueKind.Array)
            {
                // Clone so the elements stay valid after the owning document is disposed.
                response.Data = rdata.EnumerateArray().Select(e => e.Clone()).ToArray();
            }

            if (response.Id != id)
                throw new SpiceConnectionException($"unexpected response id {response.Id} (expected {id})");

            if (response.Errors.Count > 0)
                throw new SpiceApiException(module, function, id, response.Errors);

            return response;
        }
        catch (OperationCanceledException)
        {
            MarkDisconnected();
            throw;
        }
        catch (SpiceConnectionException)
        {
            MarkDisconnected();
            throw;
        }
        catch (Exception ex)
        {
            MarkDisconnected();
            throw WrapTransportException(ex);
        }
    }

    /// <summary>
    /// Classifies transport failures: socket/IO errors are wrapped in a
    /// <see cref="SpiceConnectionException"/>, anything else propagates unchanged.
    /// </summary>
    internal static Exception WrapTransportException(Exception ex) =>
        ex is SocketException or IOException
            ? new SpiceConnectionException("failed talking to the spice2x API", ex)
            : ex;

    /// <summary>
    /// Sends a <c>control.session_refresh</c> request and applies the returned session
    /// password as the new RC4 key. Call this once shortly after connecting when using a
    /// password.
    /// </summary>
    public async Task<string> RefreshSessionAsync(CancellationToken ct = default)
    {
        var response = await CallAsync("control", "session_refresh", null, ct);
        string password = response.Data.Count > 0 && response.Data[0].ValueKind == JsonValueKind.String
            ? response.Data[0].GetString()!
            : "";
        if (!string.IsNullOrEmpty(password))
            _rc4 = new SpiceRc4(password);
        return password;
    }

    private bool _disposed;

    /// <summary>Terminates the connection and releases resources.</summary>
    public void Close()
    {
        _rc4 = null;
        _stream = null;
        _client?.Dispose();
        _client = null;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;
        _disposed = true;
        Close();
        await ValueTask.CompletedTask;
    }

    private async Task EnsureConnectedAsync(CancellationToken ct)
    {
        if (_client is not null && _stream is not null && _client.Connected)
            return;

        Close();

        var client = new TcpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_connectTimeout);
        try
        {
            if (_connector is not null)
                await _connector(_host, _port, timeout.Token);
            else
                await client.ConnectAsync(_host, _port, timeout.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new SpiceConnectionException($"timed out connecting to {_host}:{_port}");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (SocketException ex)
        {
            throw new SpiceConnectionException($"cannot connect to {_host}:{_port} — is spice2x running with -api?", ex);
        }

        client.NoDelay = true;
        _client = client;
        _stream = client.GetStream();
        _rc4 = string.IsNullOrEmpty(_password) ? null : new SpiceRc4(_password);
    }

    private async Task<int> ReadResponseByteAsync(CancellationToken ct)
    {
        var one = new byte[1];
        int n = await _stream!.ReadAsync(one, ct);
        if (n == 0)
            return -1;
        byte b = one[0];
        if (_rc4 is not null)
            b ^= _rc4.NextByte();
        return b;
    }

    private void MarkDisconnected()
    {
        Close();
    }
}