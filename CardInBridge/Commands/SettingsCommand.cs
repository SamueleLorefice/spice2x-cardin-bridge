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
        Theme.Clear();
        var cfg = settings.LoadBridge();
        Branding.Header(cfg);

        ConfigEditor.Edit(cfg);
        if (!ConfigStore.Save(cfg, settings.Config))
            return 1;
        AnsiConsole.MarkupLine(Theme.Ok("Settings saved."));
        return 0;
    }
}