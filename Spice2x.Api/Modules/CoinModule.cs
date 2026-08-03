namespace Spice2x.Api.Modules;

/// <summary><c>coin</c> module — manage the coin queue and coin blocker.</summary>
public sealed class CoinModule : ModuleBase
{
    internal CoinModule(SpiceClient client) : base(client) { }

    /// <summary>Returns the number of unprocessed coins in the queue.</summary>
    public async Task<ulong> GetAsync(CancellationToken ct = default)
    {
        var response = await Client.CallAsync("coin", "get", null, ct);
        return FirstElement(response).GetUInt64();
    }

    /// <summary>Sets the number of coins in the queue for the game to process.</summary>
    public async Task SetAsync(ulong amount, CancellationToken ct = default)
    {
        await Client.CallAsync("coin", "set", new object?[] { amount }, ct);
    }

    /// <summary>Adds <paramref name="amount"/> coins to the queue (defaults to 1).</summary>
    public async Task InsertAsync(ulong amount = 1, CancellationToken ct = default)
    {
        var args = amount == 1 ? null : new object?[] { amount };
        await Client.CallAsync("coin", "insert", args, ct);
    }

    /// <summary>Returns the coin blocker state: <c>false</c> open, <c>true</c> closed.</summary>
    public async Task<bool> BlockerGetAsync(CancellationToken ct = default)
    {
        var response = await Client.CallAsync("coin", "blocker_get", null, ct);
        return FirstElement(response).GetBoolean();
    }

    /// <summary>Sets the coin blocker state: <c>false</c> open, <c>true</c> closed.</summary>
    public async Task BlockerSetAsync(bool blocked, CancellationToken ct = default)
    {
        await Client.CallAsync("coin", "blocker_set", new object?[] { blocked }, ct);
    }
}