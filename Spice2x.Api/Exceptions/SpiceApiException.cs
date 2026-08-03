namespace Spice2x.Api;

/// <summary>
/// Thrown when the spice2x API server reports one or more errors for a request.
/// </summary>
public sealed class SpiceApiException : Exception
{
    /// <summary>Error strings returned by the server in the <c>errors</c> field.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Request id the server answered for.</summary>
    public long RequestId { get; }

    /// <summary>Module the request targeted.</summary>
    public string Module { get; }

    /// <summary>Function the request targeted.</summary>
    public string Function { get; }

    internal SpiceApiException(string module, string function, long requestId, IReadOnlyList<string> errors)
        : base($"{module}.{function} failed: {string.Join("; ", errors)}")
    {
        Module = module;
        Function = function;
        RequestId = requestId;
        Errors = errors;
    }
}