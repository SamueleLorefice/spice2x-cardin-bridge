using CardInBridge.Config;
using Spectre.Console.Cli;

namespace CardInBridge.Commands;

/// <summary>Shared options for every command.</summary>
public abstract class BaseSettings : CommandSettings
{
    /// <summary>Explicit path to the config file (defaults to the roaming profile location).</summary>
    [CommandOption("--config <PATH>")]
    public string? Config { get; set; }

    /// <summary>Loads the bridge config honoring the <c>--config</c> override.</summary>
    public BridgeConfig LoadBridge() => ConfigStore.Load(Config);
}