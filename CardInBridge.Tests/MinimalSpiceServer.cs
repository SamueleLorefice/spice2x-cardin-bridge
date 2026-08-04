using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace CardInBridge.Tests;

/// <summary>
/// Minimal in-proc spice2x server for the bridge tests: reads one NUL-terminated JSON
/// request per connection and replies with the responder's JSON (with <c>__ID__</c> replaced
/// by the request id). Returning <see langword="null"/> closes the connection without a reply.
/// </summary>
internal sealed class MinimalSpiceServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly Func<string, string?> _responder;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loop;

    public MinimalSpiceServer(Func<string, string?> responder)
    {
        _responder = responder;
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _loop = Task.Run(AcceptLoop);
    }

    public int Port { get; }

    private async Task AcceptLoop()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                TcpClient client = await _listener.AcceptTcpClientAsync(_cts.Token);
                _ = Task.Run(() => Handle(client));
            }
            catch (OperationCanceledException)
            {
            }
            catch (SocketException)
            {
            }
        }
    }

    private async Task Handle(TcpClient client)
    {
        try
        {
            using var stream = client.GetStream();
            while (true)
            {
                var bytes = new List<byte>();
                int b;
                while ((b = stream.ReadByte()) >= 0 && b != 0)
                    bytes.Add((byte)b);
                if (b < 0 || bytes.Count == 0)
                    break;

                string json = Encoding.UTF8.GetString(bytes.ToArray());
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                string call = $"{root.GetProperty("module").GetString()}.{root.GetProperty("function").GetString()}";
                long id = root.GetProperty("id").GetInt64();

                string? body = _responder(call);
                if (body is null)
                    return;

                body = body.Replace("__ID__", id.ToString());
                byte[] frame = Encoding.UTF8.GetBytes(body + "\0");
                await stream.WriteAsync(frame, 0, frame.Length);
                await stream.FlushAsync();
            }
        }
        catch
        {
        }
        finally
        {
            client.Dispose();
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _listener.Stop();
        try
        {
            await _loop;
        }
        catch
        {
        }
    }
}
