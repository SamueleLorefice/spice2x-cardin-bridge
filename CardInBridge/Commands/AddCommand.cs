using CardInBridge.Config;
using CardInBridge.Ui;
using Spectre.Console;
using Spectre.Console.Cli;

namespace CardInBridge.Commands;

/// <summary>Adds or replaces a physical-card UID -&gt; code mapping.</summary>
public sealed class AddCommand : Command<AddCommand.Settings>
{
    public sealed class Settings : BaseSettings
    {
        [CommandArgument(0, "<UID>")]
        public string Uid { get; set; } = "";

        [CommandArgument(1, "<CODE>")]
        public string Code { get; set; } = "";

        [CommandOption("--name <NAME>")]
        public string? Name { get; set; }
    }

    public sealed override int Execute(CommandContext context, Settings settings)
    {
        Theme.Clear();
        var cfg = settings.LoadBridge();

        string uid = BridgeConfig.NormalizeUid(settings.Uid);
        string code = settings.Code.ToUpperInvariant();

        if (!BridgeConfig.IsValidCode(code))
        {
            AnsiConsole.MarkupLine(Theme.Err("Code must be exactly 16 hex characters."));
            return 2;
        }

        var existing = cfg.FindByUid(uid);
        if (existing is not null)
            AnsiConsole.MarkupLine($"{Theme.Warn("Replacing existing mapping")} {existing.Code} ({Branding.Esc(existing.Name)}) for {uid}.");

        cfg.Cards.RemoveAll(c => string.Equals(BridgeConfig.NormalizeUid(c.Uid), uid, StringComparison.Ordinal));
        cfg.Cards.Add(new CardEntry { Uid = uid, Code = code, Name = settings.Name ?? "" });
        ConfigStore.Save(cfg, settings.Config);

        string nameSuffix = string.IsNullOrEmpty(settings.Name) ? "" : $" ({Branding.Esc(settings.Name!)})";
        AnsiConsole.MarkupLine($"Saved: [{Theme.Hex(Theme.Cyan)}]{uid}[/] -> [{Theme.Hex(Theme.Violet)}]{code}[/]{nameSuffix}");
        return 0;
    }
}