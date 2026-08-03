using CardInBridge.Ui;
using Spectre.Console;
using Spectre.Console.Cli;

namespace CardInBridge.Commands;

/// <summary>Runs the tap-to-card-in bridge.</summary>
public sealed class BridgeCommand : AsyncCommand<BridgeCommand.Settings>
{
    public sealed class Settings : BaseSettings
    {
        [CommandOption("--log-file <PATH>")]
        public string? LogFile { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        Branding.Header(Config.ConfigStore.DefaultPath);
        var cfg = settings.LoadBridge();

        var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

        try
        {
            return await BridgeUi.RunAsync(cfg, settings.LogFile, cts.Token);
        }
        finally
        {
            cts.Dispose();
        }
    }
}