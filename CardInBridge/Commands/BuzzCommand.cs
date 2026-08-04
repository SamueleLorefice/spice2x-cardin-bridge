using CardInBridge.SmartReader;
using CardInBridge.Ui;
using Spectre.Console;
using Spectre.Console.Cli;

namespace CardInBridge.Commands;

/// <summary>Sets the reader's card-detection buzzer on/off immediately.</summary>
public sealed class BuzzCommand : Command<BuzzCommand.Settings>
{
    public sealed class Settings : BaseSettings
    {
        [CommandArgument(0, "<on|off>")]
        public string State { get; set; } = "";
    }

    public sealed override int Execute(CommandContext context, Settings settings)
    {
        Theme.Clear();
        Branding.Bar();

        bool enable;
        if (settings.State.Equals("on", StringComparison.OrdinalIgnoreCase))
            enable = true;
        else if (settings.State.Equals("off", StringComparison.OrdinalIgnoreCase))
            enable = false;
        else
        {
            AnsiConsole.MarkupLine(Theme.Err("Usage: buzz <on|off>"));
            return 2;
        }

        var cfg = settings.LoadBridge();
        string? reader = ReaderPicker.Pick(cfg.Reader);
        if (reader is null)
        {
            AnsiConsole.MarkupLine(Theme.Err("No card reader detected."));
            return 1;
        }

        var (ok, message) = WinSCard.SetCardDetectionBuzz(reader, enable);
        AnsiConsole.MarkupLine(ok ? Theme.Ok(Markup.Escape(message)) : Theme.Err(Markup.Escape(message)));
        return ok ? 0 : 1;
    }
}