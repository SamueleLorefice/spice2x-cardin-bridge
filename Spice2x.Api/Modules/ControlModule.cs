namespace Spice2x.Api.Modules;

/// <summary>
/// <c>control</c> module — process control. Most calls require a password; the exceptions
/// are <see cref="RefreshSessionAsync"/> and <see cref="RaiseAsync"/> (both documented to
/// work without one).
/// </summary>
public sealed class ControlModule : ModuleBase
{
    internal ControlModule(SpiceClient client) : base(client) { }

    /// <summary>Raises a signal to the current process.</summary>
    public async Task RaiseAsync(SpiceSignal signal, CancellationToken ct = default)
    {
        await Client.CallAsync("control", "raise", new object?[] { signal.ToWire() }, ct);
    }

    /// <summary>Ends the game process (optional exit code). The connection is expected to drop.</summary>
    public async Task ExitAsync(int? code = null, CancellationToken ct = default)
    {
        await IgnoreBrokenConnectionAsync(
            () => Client.CallAsync("control", "exit", code is null ? null : new object?[] { code }, ct));
    }

    /// <summary>Restarts the game process. The connection is expected to drop.</summary>
    public async Task RestartAsync(CancellationToken ct = default)
    {
        await IgnoreBrokenConnectionAsync(() => Client.CallAsync("control", "restart", null, ct));
    }

    /// <summary>Force-shuts down the computer. The connection is expected to drop.</summary>
    public async Task ShutdownAsync(CancellationToken ct = default)
    {
        await IgnoreBrokenConnectionAsync(() => Client.CallAsync("control", "shutdown", null, ct));
    }

    /// <summary>Force-reboots the computer. The connection is expected to drop.</summary>
    public async Task RebootAsync(CancellationToken ct = default)
    {
        await IgnoreBrokenConnectionAsync(() => Client.CallAsync("control", "reboot", null, ct));
    }

    /// <summary>
    /// Refreshes the session: the server returns a new secure password which replaces the
    /// current RC4 key on this connection. Call it once shortly after connecting when using
    /// a password. The single exception to the password requirement (along with
    /// <see cref="RaiseAsync"/>).
    /// </summary>
    public Task<string> RefreshSessionAsync(CancellationToken ct = default) =>
        Client.RefreshSessionAsync(ct);

    private async Task IgnoreBrokenConnectionAsync(Func<Task> send)
    {
        try
        {
            await send();
        }
        catch (SpiceConnectionException)
        {
            // expected: the server terminates the connection while processing the request
        }
    }
}