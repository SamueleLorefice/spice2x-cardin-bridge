namespace Spice2x.Api;

/// <summary>
/// Thrown when the transport fails (cannot connect, connection lost, protocol error, or a
/// malformed/unparseable response). This is distinct from <see cref="SpiceApiException"/>
/// which represents a server error reported through the <c>errors</c> field.
/// </summary>
public sealed class SpiceConnectionException : Exception
{
    public SpiceConnectionException(string message) : base(message) { }
    public SpiceConnectionException(string message, Exception inner) : base(message, inner) { }
}
