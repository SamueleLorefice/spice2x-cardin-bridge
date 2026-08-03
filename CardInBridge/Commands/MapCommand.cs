using CardInBridge.Ui;
using Spectre.Console;
using Spectre.Console.Cli;

namespace CardInBridge.Commands;

/// <summary>Prints the current card mappings and connection settings.</summary>
public sealed class MapCommand : Command<MapCommand.Settings>
{
    public sealed class Settings : BaseSettings
    {
    }

    public sealed override int Execute(CommandContext context, Settings settings)
    {
        Branding.Header(Config.ConfigStore.DefaultPath);
        var cfg = settings.LoadBridge();

        AnsiConsole.Write(Branding.MapTable(cfg));
        AnsiConsole.WriteLine();
        Branding.PrintSettings(cfg);
        return 0;
    }
}