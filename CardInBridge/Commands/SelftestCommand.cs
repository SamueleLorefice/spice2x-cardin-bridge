using CardInBridge.Config;
using CardInBridge.Ui;
using Spice2x.Api;
using Spectre.Console;
using Spectre.Console.Cli;

namespace CardInBridge.Commands;

/// <summary>Inserts a code into the game through the API without tapping a card.</summary>
public sealed class SelftestCommand : AsyncCommand<SelftestCommand.Settings>
{
    public sealed class Settings : BaseSettings
    {
        [CommandOption("--code <HEX>")]
        public string? Code { get; set; }

        [CommandOption("--player <0|1>")]
        public int? Player { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        Branding.Bar();
        var cfg = settings.LoadBridge();

        string code = (settings.Code ?? cfg.DefaultCode).ToUpperInvariant();
        if (!BridgeConfig.IsValidCode(code))
        {
            AnsiConsole.MarkupLine("[red]No valid code to insert.[/] Set one with [cyan]--code[/] or as the DefaultCode in settings.");
            return 2;
        }

        int player = settings.Player ?? cfg.Player;
        string playerLabel = player == 0 ? "P1" : "P2";
        AnsiConsole.MarkupLine($"Inserting [bold]{code}[/] into [bold]{playerLabel}[/] via {cfg.ApiHost}:{cfg.ApiPort}…");

        string password = cfg.ApiPassword;
        await using var client = new SpiceClient(cfg.ApiHost, cfg.ApiPort, string.IsNullOrEmpty(password) ? null : password);

        try
        {
            await client.Card.InsertAsync(player, code);
            AnsiConsole.MarkupLine("[green]OK — card inserted.[/]");
            return 0;
        }
        catch (SpiceApiException ex)
        {
            AnsiConsole.MarkupLine($"[red]Server error:[/] {ex.Message}");
        }
        catch (SpiceConnectionException ex)
        {
            AnsiConsole.MarkupLine($"[red]Connection error:[/] {ex.Message}");
        }
        return 1;
    }
}