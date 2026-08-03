using System.Text.Json;
using Spice2x.Api.Models;

namespace Spice2x.Api.Modules;

/// <summary><c>buttons</c> module — read/write button input overrides.</summary>
public sealed class ButtonsModule : ModuleBase
{
    internal ButtonsModule(SpiceClient client) : base(client) { }

    /// <summary>Returns all buttons as <c>name, value(0/1), active</c> states.</summary>
    public async Task<IReadOnlyList<InputState>> ReadAsync(CancellationToken ct = default)
    {
        var response = await Client.CallAsync("buttons", "read", null, ct);
        return AnalogsModule.ParseStates(response);
    }

    /// <summary>Applies the given button states (true = pressed) as overrides.</summary>
    public async Task WriteAsync(IEnumerable<(string Name, bool Value)> states, CancellationToken ct = default)
    {
        var args = states.Select(s => (object?)new object?[] { s.Name, s.Value }).ToArray();
        await Client.CallAsync("buttons", "write", args, ct);
    }

    /// <summary>Removes overrides; pass <c>null</c>/empty to clear all buttons.</summary>
    public async Task WriteResetAsync(IEnumerable<string>? names = null, CancellationToken ct = default)
    {
        var args = names is null ? null : names.Select(n => (object?)n).ToArray();
        await Client.CallAsync("buttons", "write_reset", args, ct);
    }
}