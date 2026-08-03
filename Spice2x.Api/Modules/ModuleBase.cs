using System.Text.Json;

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
}