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
        Theme.Clear();
        var cfg = settings.LoadBridge();
        Branding.Header(cfg);

        string code = (settings.Code ?? cfg.DefaultCode).ToUpperInvariant();
        if (!BridgeConfig.IsValidCode(code))
        {
            AnsiConsole.MarkupLine(Theme.Err("No valid code to insert.") + $" Set one with [cyan]--code[/] or as the DefaultCode in settings.");
            return 2;
        }

        int player = settings.Player ?? cfg.Player;
        if (player is not (0 or 1))
        {
            AnsiConsole.MarkupLine(Theme.Err($"Player must be 0 (P1) or 1 (P2), got {player}."));
            return 2;
        }
        string playerLabel = player == 0 ? "P1" : "P2";
        AnsiConsole.MarkupLine($"Inserting [{Theme.Hex(Theme.Violet)}]{code}[/] into [{Theme.Hex(Theme.Cyan)}]{playerLabel}[/] via {cfg.ApiHost}:{cfg.ApiPort}…");

        string password = cfg.ApiPassword;
        await using var client = new SpiceClient(cfg.ApiHost, cfg.ApiPort, string.IsNullOrEmpty(password) ? null : password);

        if (!string.IsNullOrEmpty(password))
            await client.RefreshSessionAsync();

        try
        {
            await client.Card.InsertAsync(player, code);
            AnsiConsole.MarkupLine(Theme.Ok("OK — card inserted."));
            return 0;
        }
        catch (SpiceApiException ex)
        {
            AnsiConsole.MarkupLine(Theme.Err($"Server error: {ex.Message}"));
        }
        catch (SpiceConnectionException ex)
        {
            AnsiConsole.MarkupLine(Theme.Err($"Connection error: {ex.Message}"));
        }
        return 1;
    }
}