using System.Text.Json;
using Spice2x.Api.Models;

namespace Spice2x.Api.Modules;

/// <summary><c>touch</c> module — read/write touch point overrides.</summary>
public sealed class TouchModule : ModuleBase
{
    internal TouchModule(SpiceClient client) : base(client) { }

    /// <summary>Returns the current touch points as <c>id, x, y</c>.</summary>
    public async Task<IReadOnlyList<TouchPoint>> ReadAsync(CancellationToken ct = default)
    {
        var response = await Client.CallAsync("touch", "read", null, ct);
        var result = new List<TouchPoint>(response.Data.Count);
        foreach (var item in response.Data)
        {
            if (item.ValueKind != JsonValueKind.Array || item.GetArrayLength() < 3)
                continue;
            var e = item.EnumerateArray().ToArray();
            result.Add(new TouchPoint(e[0].GetInt32(), e[1].GetInt32(), e[2].GetInt32()));
        }
        return result;
    }

    /// <summary>Adds/overrides the given touch points.</summary>
    public async Task WriteAsync(IEnumerable<(int Id, int X, int Y)> points, CancellationToken ct = default)
    {
        var args = points.Select(p => (object?)new object?[] { p.Id, p.X, p.Y }).ToArray();
        await Client.CallAsync("touch", "write", args, ct);
    }

    /// <summary>Removes the touch points matching the given ids.</summary>
    public async Task WriteResetAsync(IEnumerable<int> ids, CancellationToken ct = default)
    {
        var args = ids.Select(i => (object?)i).ToArray();
        await Client.CallAsync("touch", "write_reset", args, ct);
    }
}