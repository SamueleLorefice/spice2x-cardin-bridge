namespace Spice2x.Api;

/// <summary>Signals that can be raised against the game process via <c>control.raise</c>.</summary>
public enum SpiceSignal
{
    SigAbort,
    SigFpe,
    SigIll,
    SigInt,
    SigSegv,
    SigTerm,
}

internal static class SpiceSignalExtensions
{
    public static string ToWire(this SpiceSignal signal) => signal switch
    {
        SpiceSignal.SigAbort => "SIGABRT",
        SpiceSignal.SigFpe => "SIGFPE",
        SpiceSignal.SigIll => "SIGILL",
        SpiceSignal.SigInt => "SIGINT",
        SpiceSignal.SigSegv => "SIGSEGV",
        SpiceSignal.SigTerm => "SIGTERM",
        _ => throw new ArgumentOutOfRangeException(nameof(signal)),
    };
}