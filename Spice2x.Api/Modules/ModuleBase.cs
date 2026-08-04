using System.Text.Json;
using Spice2x.Api.Models;

namespace Spice2x.Api.Modules;

/// <summary>Shared helpers for module classes.</summary>
public abstract class ModuleBase
{
    protected readonly SpiceClient Client;

    protected ModuleBase(SpiceClient client) => Client = client;

    protected static JsonElement FirstElement(SpiceResponse response) =>
        response.Data.Count switch
        {
            0 => throw new SpiceConnectionException("the API returned no data element"),
            _ => response.Data[0],
        };

    protected static T First<T>(SpiceResponse response) =>
        FirstElement(response).Deserialize<T>(SpiceClient.JsonOptions)
        ?? throw new SpiceConnectionException("the API returned an unparseable data element");

    /// <summary>Parses the uniform <c>name, value/state, active</c> input-state array shared by the analogs/buttons/lights wire shapes.</summary>
    protected static IReadOnlyList<InputState> ParseStates(SpiceResponse response)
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

    protected static string GetString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : "";

    protected static double GetDouble(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.Number
            ? value.GetDouble()
            : 0;
}