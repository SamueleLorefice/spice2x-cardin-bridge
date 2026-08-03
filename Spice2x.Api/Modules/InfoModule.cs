using Spice2x.Api.Models;

namespace Spice2x.Api.Modules;

/// <summary><c>info</c> module — read-only diagnostics about the spice2x instance.</summary>
public sealed class InfoModule : ModuleBase
{
    internal InfoModule(SpiceClient client) : base(client) { }

    /// <summary>Returns the AVS model/dest/spec/rev/ext of the running cabinet.</summary>
    public async Task<AvsInfo> GetAvsAsync(CancellationToken ct = default)
    {
        var response = await Client.CallAsync("info", "avs", null, ct);
        return First<AvsInfo>(response);
    }

    /// <summary>Returns the launcher version, compile date/time, system time and process args.</summary>
    public async Task<LauncherInfo> GetLauncherAsync(CancellationToken ct = default)
    {
        var response = await Client.CallAsync("info", "launcher", null, ct);
        return First<LauncherInfo>(response);
    }

    /// <summary>Returns physical and virtual memory usage of the spice2x process.</summary>
    public async Task<MemoryInfo> GetMemoryAsync(CancellationToken ct = default)
    {
        var response = await Client.CallAsync("info", "memory", null, ct);
        return First<MemoryInfo>(response);
    }
}