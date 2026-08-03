using CardInBridge.Config;
using CardInBridge.Services;
using CardInBridge.Ui;
using Spectre.Console;
using Spectre.Console.Cli;

namespace CardInBridge.Commands;

/// <summary>Interactive editor for the connection + default-code settings.</summary>
public sealed class SettingsCommand : Command<SettingsCommand.Settings>
{
    public sealed class Settings : BaseSettings
    {
    }

    public sealed override int Execute(CommandContext context, Settings settings)
    {
        Branding.Bar();
        var cfg = settings.LoadBridge();

        ConfigEditor.Edit(cfg);
        ConfigStore.Save(cfg, settings.Config);
        AnsiConsole.MarkupLine("[green]Settings saved.[/]");
        return 0;
    }
}