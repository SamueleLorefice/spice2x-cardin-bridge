using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace CardInBridge;

/// <summary>Client for spice2x's TCP/JSON API (card.insert etc.).</summary>
internal static class SpiceApi
{
    public static async Task<(bool ok, string message)> InsertAsync(string host, int port, string? password, int player, string code)
    {
        var json = $"{{\"id\":1,\"module\":\"card\",\"function\":\"insert\",\"params\":[{player},\"{code.ToUpperInvariant()}\"]}}";
        return await TransactAsync(host, port, password, json);
    }

    public static async Task<(bool ok, string message)> TransactAsync(string host, int port, string? password, string json)
    {
        try
        {
            using var client = new TcpClient();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await client.ConnectAsync(host, port, cts.Token);

            byte[] payload = Encoding.UTF8.GetBytes(json);
            var key = string.IsNullOrEmpty(password) ? null : Encoding.UTF8.GetBytes(password!);
            byte[] wire = key is null ? payload : Rc4.Apply(payload, key);

            var stream = client.GetStream();
            await stream.WriteAsync(wire, cts.Token);
            stream.WriteByte(0); // NUL terminator
            await stream.FlushAsync(cts.Token);

            // Read until NUL terminator.
            var buffer = new MemoryStream();
            var one = new byte[1];
            while (true)
            {
                int n = await stream.ReadAsync(one, cts.Token);
                if (n == 0)
                    break;
                if (one[0] == 0)
                    break;
                buffer.WriteByte(one[0]);
            }

            byte[] body = buffer.ToArray();
            if (key is not null)
                body = Rc4.Apply(body, key);

            string text = Encoding.UTF8.GetString(body);
            if (string.IsNullOrWhiteSpace(text))
                return (false, "empty response from API");

            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.TryGetProperty("errors", out var errors) && errors.GetArrayLength() > 0)
            {
                var list = new List<string>();
                foreach (var e in errors.EnumerateArray())
                    list.Add(e.GetString() ?? "?");
                return (false, "server errors: " + string.Join("; ", list));
            }
            return (true, text);
        }
        catch (SocketException ex)
        {
            return (false, $"cannot reach API at {host}:{port} — is spice2x running with -api? ({ex.Message})");
        }
        catch (Exception ex)
        {
            return (false, $"API error: {ex.Message}");
        }
    }
}

/// <summary>Minimal RC4, used for spice2x API password encryption.</summary>
internal static class Rc4
{
    public static byte[] Apply(byte[] data, byte[] key)
    {
        var s = new byte[256];
        for (int i = 0; i < 256; i++)
            s[i] = (byte)i;

        int j = 0;
        for (int i = 0; i < 256; i++)
        {
            j = (j + s[i] + key[i % key.Length]) & 0xFF;
            (s[i], s[j]) = (s[j], s[i]);
        }

        var result = new byte[data.Length];
        int a = 0, b = 0;
        for (int i = 0; i < data.Length; i++)
        {
            a = (a + 1) & 0xFF;
            b = (b + s[a]) & 0xFF;
            (s[a], s[b]) = (s[b], s[a]);
            result[i] = (byte)(data[i] ^ s[(s[a] + s[b]) & 0xFF]);
        }
        return result;
    }
}
