using System.Text.RegularExpressions;

namespace Spice2x.Api.Modules;

/// <summary><c>card</c> module — insert a card into the game reader slot.</summary>
public sealed partial class CardModule : ModuleBase
{
    internal CardModule(SpiceClient client) : base(client) { }

    /// <summary>
    /// Inserts a card into the game's card reader slot. The game reads it via the emulated
    /// card readers, so it will card-in with the supplied e-AMUSEMENT code.
    /// </summary>
    /// <param name="index">Reader slot: 0 = P1, 1 = P2.</param>
    /// <param name="cardId">A valid 16-character hexadecimal code (e.g. <c>E0040001ABCDEF12</c>).</param>
    /// <param name="ct">Cancellation token.</param>
    public async Task InsertAsync(int index, string cardId, CancellationToken ct = default)
    {
        if (index is not 0 and not 1)
            throw new ArgumentOutOfRangeException(nameof(index), index, "reader slot must be 0 (P1) or 1 (P2)");
        if (!CardIdPattern().IsMatch(cardId))
            throw new ArgumentException("cardId must be exactly 16 hexadecimal characters.", nameof(cardId));

        await Client.CallAsync("card", "insert", new object?[] { index, cardId.ToUpperInvariant() }, ct);
    }

    [GeneratedRegex("^[0-9A-Fa-f]{16}$")]
    private static partial Regex CardIdPattern();
}