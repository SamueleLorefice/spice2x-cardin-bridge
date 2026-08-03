using System.Text.Json;
using Spice2x.Api.Models;

namespace Spice2x.Api.Modules;

/// <summary><c>analogs</c> module — read/write analog input overrides.</summary>
public sealed class AnalogsModule : ModuleBase
{
    internal AnalogsModule(SpiceClient client) : base(client) { }

    /// <summary>Returns all analog inputs as <c>name, value, active</c> states.</summary>
    public async Task<IReadOnlyList<InputState>> ReadAsync(CancellationToken ct = default)
    {
        var response = await Client.CallAsync("analogs", "read", null, ct);
        return ParseStates(response);
    }

    /// <summary>Applies the given analog values as overrides (active while set).</summary>
    public async Task WriteAsync(IEnumerable<(string Name, double Value)> states, CancellationToken ct = default)
    {
        var args = states.Select(s => (object?)new object?[] { s.Name, s.Value }).ToArray();
        await Client.CallAsync("analogs", "write", args, ct);
    }

    /// <summary>Removes overrides; pass <c>null</c>/empty to clear all analogs.</summary>
    public async Task WriteResetAsync(IEnumerable<string>? names = null, CancellationToken ct = default)
    {
        var args = names is null ? null : names.Select(n => (object?)n).ToArray();
        await Client.CallAsync("analogs", "write_reset", args, ct);
    }

    internal static IReadOnlyList<InputState> ParseStates(SpiceResponse response)
    {
        var result = new List<InputState>(response.Data.Count);
        foreach (var item in response.Data)
        {
            if (item.ValueKind != JsonValueKind.Object)
                continue;
            result.Add(new InputState(
                GetString(item, "name"),
                GetDouble(item, "state"),
                item.TryGetProperty("active", out var active) && active.ValueKind == JsonValueKind.True));
        }
        return result;
    }

    internal static string GetString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    internal static double GetDouble(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.Number
            ? value.GetDouble()
            : 0;
}