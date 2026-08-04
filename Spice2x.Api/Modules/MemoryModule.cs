using System.Text.Json;

namespace Spice2x.Api.Modules;

/// <summary><c>memory</c> module — direct read/write of the process memory by file offsets. Requires a password.</summary>
public sealed class MemoryModule : ModuleBase
{
    internal MemoryModule(SpiceClient client) : base(client) { }

    /// <summary>Writes <paramref name="data"/> (hex) at the given file offset of <paramref name="dllName"/>.</summary>
    public async Task WriteAsync(string dllName, string data, int offset, CancellationToken ct = default)
    {
        await Client.CallAsync("memory", "write", new object?[] { dllName, data, offset }, ct);
    }

    /// <summary>Reads <paramref name="size"/> bytes from the given offset and returns them as hex.</summary>
    public async Task<string> ReadAsync(string dllName, int offset, int size, CancellationToken ct = default)
    {
        var response = await Client.CallAsync("memory", "read", new object?[] { dllName, offset, size }, ct);
        var element = FirstElement(response);
        return element.ValueKind == JsonValueKind.String
            ? element.GetString()!
            : throw new SpiceConnectionException("the API returned an unparseable data element");
    }

    /// <summary>
    /// Finds a signature in the module, optionally replaces it, and returns the replacement
    /// offset. Unknown bytes in the signature are masked with <c>??</c>.
    /// </summary>
    public async Task<string> PatchSignatureAsync(
        string dllName, string signature, string replacement, int offset, int usage, CancellationToken ct = default)
    {
        var response = await Client.CallAsync(
            "memory", "signature",
            new object?[] { dllName, signature, replacement, offset, usage }, ct);
        var element = FirstElement(response);
        return element.ValueKind == JsonValueKind.Number
            ? element.GetInt64().ToString()
            : throw new SpiceConnectionException("the API returned an unparseable data element");
    }
}