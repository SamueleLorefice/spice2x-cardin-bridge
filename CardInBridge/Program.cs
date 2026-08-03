using CardInBridge.Commands;
using CardInBridge.Config;
using Spectre.Console;

// First run after the restructure: carry the legacy bin\cardmap.json over if present.
if (ConfigStore.MigrateFromLegacy())
{
    AnsiConsole.MarkupLine("[yellow]Migrated existing card mappings to[/] " +
                           $"{ConfigStore.DefaultPath}");
}

var app = new Spectre.Console.Cli.CommandApp<MenuCommand>();
app.Configure(config =>
{
    config.Settings.ApplicationName = "CardInBridge";
    config.AddCommand<BridgeCommand>("bridge");
    config.AddCommand<ScanCommand>("scan");
    config.AddCommand<MapCommand>("map");
    config.AddCommand<ListCommand>("list");
    config.AddCommand<AddCommand>("add");
    config.AddCommand<RemoveCommand>("remove");
    config.AddCommand<SettingsCommand>("settings");
    config.AddCommand<SelftestCommand>("selftest");
    config.AddCommand<BuzzCommand>("buzz");
});

return await app.RunAsync(args);