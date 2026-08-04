using System.Text.Json;

namespace Spice2x.Api.Modules;

/// <summary><c>keypads</c> module — emulate the number keypads (0-9, A = double zero, D = decimal).</summary>
public sealed class KeypadsModule : ModuleBase
{
    internal KeypadsModule(SpiceClient client) : base(client) { }

    /// <summary>Writes all characters of <paramref name="input"/> sequentially to the keypad.</summary>
    public async Task WriteAsync(int keypad, string input, CancellationToken ct = default)
    {
        await Client.CallAsync("keypads", "write", new object?[] { keypad, input }, ct);
    }

    /// <summary>
    /// Clears all overrides, then applies each character of <paramref name="input"/> as a
    /// pressed-key override.
    /// </summary>
    public async Task SetAsync(int keypad, string input, CancellationToken ct = default)
    {
        var args = new List<object?> { keypad };
        foreach (char c in input)
            args.Add(c.ToString());
        await Client.CallAsync("keypads", "set", args, ct);
    }

    /// <summary>
    /// Returns all currently pressed keys of the specified keypad.
    /// </summary>
    /// <remarks>
    /// The payload is a variable-length array whose element shape is not fixed by the wire
    /// protocol, so it is deliberately passed through raw for consumers to parse.
    /// </remarks>
    public async Task<IReadOnlyList<JsonElement>> GetAsync(int keypad, CancellationToken ct = default)
    {
        var response = await Client.CallAsync("keypads", "get", new object?[] { keypad }, ct);
        return response.Data;
    }
}