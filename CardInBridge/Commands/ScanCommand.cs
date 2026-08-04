using CardInBridge.SmartReader;
using CardInBridge.Ui;
using Spectre.Console;
using Spectre.Console.Cli;

namespace CardInBridge.Commands;

/// <summary>Reads the UID of the card on the reader and shows whether it maps to a code.</summary>
public sealed class ScanCommand : AsyncCommand<ScanCommand.Settings>
{
    public sealed class Settings : BaseSettings
    {
        [CommandOption("--timeout <SECONDS>")]
        public int Timeout { get; set; } = 30;
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        Theme.Clear();
        var cfg = settings.LoadBridge();
        Branding.Header(cfg);

        string? reader = ReaderPicker.Pick(cfg.Reader);
        if (reader is null)
        {
            AnsiConsole.MarkupLine(Theme.Err("No card reader detected."));
            return 1;
        }

        AnsiConsole.MarkupLine($"Reader : [{Theme.Hex(Theme.Cyan)}]{reader}[/]");
        AnsiConsole.MarkupLine($"Scanning for a card ({settings.Timeout}s); place one on the reader…");

        string? uid = await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .StartAsync("Waiting for card…", async _ =>
                await Task.Run(() => ReaderPicker.WaitForCard(reader, settings.Timeout)));

        if (uid is null)
        {
            AnsiConsole.MarkupLine(Theme.Info("No card detected within the timeout."));
            return 1;
        }

        AnsiConsole.MarkupLine($"UID : [{Theme.Hex(Theme.Green)}]{uid}[/]");
        var match = cfg.FindByUid(uid);
        if (match is null)
        {
            AnsiConsole.MarkupLine(Theme.Info("No mapping for this card yet — use add to assign one."));
        }
        else
        {
            AnsiConsole.MarkupLine($"Maps to : [{Theme.Hex(Theme.Violet)}]{match.Code}[/] ({Markup.Escape(match.Name)})");
        }
        return 0;
    }
}