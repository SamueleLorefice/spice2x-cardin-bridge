using System.Text.Json;

namespace Spice2x.Api.Modules;

/// <summary><c>iidx</c> module — IIDX-specific extras (16-segment ticker, tape LEDs).</summary>
public sealed class IidxModule : ModuleBase
{
    internal IidxModule(SpiceClient client) : base(client) { }

    /// <summary>
    /// Returns the characters currently shown on the 16-segment display.
    /// </summary>
    /// <remarks>
    /// The ticker payload is a variable-length array whose element shape is not fixed by
    /// the wire protocol, so it is deliberately passed through raw for consumers to parse.
    /// </remarks>
    public async Task<IReadOnlyList<JsonElement>> GetTickerAsync(CancellationToken ct = default)
    {
        var response = await Client.CallAsync("iidx", "ticker_get", null, ct);
        return response.Data;
    }

    /// <summary>Sets the ticker text and disables writes from the game.</summary>
    public async Task TickerSetAsync(string text, CancellationToken ct = default)
    {
        await Client.CallAsync("iidx", "ticker_set", new object?[] { text }, ct);
    }

    /// <summary>Re-enables game writes to the ticker.</summary>
    public async Task TickerResetAsync(CancellationToken ct = default)
    {
        await Client.CallAsync("iidx", "ticker_reset", null, ct);
    }

    /// <summary>
    /// Returns the current tape LED states for the named LEDs (or all when none given).
    /// </summary>
    /// <remarks>
    /// The tape-LED payload is a variable-length array whose element shape is not fixed by
    /// the wire protocol, so it is deliberately passed through raw for consumers to parse.
    /// </remarks>
    public async Task<IReadOnlyList<JsonElement>> GetTapeledAsync(IEnumerable<string>? names = null, CancellationToken ct = default)
    {
        var args = names is null ? null : names.Select(n => (object?)n).ToArray();
        var response = await Client.CallAsync("iidx", "tapeled_get", args, ct);
        return response.Data;
    }
}