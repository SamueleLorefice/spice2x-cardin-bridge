using Spice2x.Api.Models;

namespace Spice2x.Api.Modules;

/// <summary><c>lights</c> module — read/write light output overrides.</summary>
public sealed class LightsModule : ModuleBase
{
    internal LightsModule(SpiceClient client) : base(client) { }

    /// <summary>Returns all lights (or only the named ones) as <c>name, value, active</c> states.</summary>
    public async Task<IReadOnlyList<InputState>> ReadAsync(IEnumerable<string>? names = null, CancellationToken ct = default)
    {
        var args = names is null ? null : names.Select(n => (object?)n).ToArray();
        var response = await Client.CallAsync("lights", "read", args, ct);
        return AnalogsModule.ParseStates(response);
    }

    /// <summary>Applies the given light values as overrides (active while set).</summary>
    public async Task WriteAsync(IEnumerable<(string Name, double Value)> states, CancellationToken ct = default)
    {
        var args = states.Select(s => (object?)new object?[] { s.Name, s.Value }).ToArray();
        await Client.CallAsync("lights", "write", args, ct);
    }

    /// <summary>Removes overrides; pass <c>null</c>/empty to clear all lights.</summary>
    public async Task WriteResetAsync(IEnumerable<string>? names = null, CancellationToken ct = default)
    {
        var args = names is null ? null : names.Select(n => (object?)n).ToArray();
        await Client.CallAsync("lights", "write_reset", args, ct);
    }
}