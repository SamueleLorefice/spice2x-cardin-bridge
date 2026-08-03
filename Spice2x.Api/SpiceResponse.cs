using System.Text.Json;

namespace Spice2x.Api;

/// <summary>
/// A parsed API response. <see cref="Data"/> is the raw <c>data</c> array; each module
/// interprets it into a typed result.
/// </summary>
public sealed class SpiceResponse
{
    /// <summary>The request id echoed back by the server.</summary>
    public long Id { get; set; }

    /// <summary>Server-reported errors. Empty when the call succeeded.</summary>
    public IReadOnlyList<string> Errors { get; set; } = Array.Empty<string>();

    /// <summary>The <c>data</c> array returned by the server.</summary>
    public IReadOnlyList<JsonElement> Data { get; set; } = Array.Empty<JsonElement>();
}