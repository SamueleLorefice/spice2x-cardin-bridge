using CardInBridge.Config;
using CardInBridge.Ui;
using Spectre.Console;
using Spectre.Console.Cli;

namespace CardInBridge.Commands;

/// <summary>Removes a card mapping by UID.</summary>
public sealed class RemoveCommand : Command<RemoveCommand.Settings>
{
    public sealed class Settings : BaseSettings
    {
        [CommandArgument(0, "<UID>")]
        public string Uid { get; set; } = "";
    }

    public sealed override int Execute(CommandContext context, Settings settings)
    {
        Theme.Clear();
        var cfg = settings.LoadBridge();
        string norm = BridgeConfig.NormalizeUid(settings.Uid);

        int removed = cfg.RemoveByUid(norm);
        if (removed == 0)
        {
            AnsiConsole.MarkupLine(Theme.Err($"No mapping found for UID {norm}."));
            return 1;
        }

        if (!ConfigStore.Save(cfg, settings.Config))
            return 1;
        AnsiConsole.MarkupLine(Theme.Ok($"Removed mapping for {norm}."));
        return 0;
    }
}