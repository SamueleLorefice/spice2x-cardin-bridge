using CardInBridge.Config;
using Spectre.Console;

namespace CardInBridge.Ui;

/// <summary>Shared rendering helpers for the console app.</summary>
public static class Branding
{
    public static void Header(string configPath)
    {
        AnsiConsole.Write(new Rule("[bold cyan]CardInBridge[/] — ACR122U → spice2x card bridge").LeftJustified());
        AnsiConsole.WriteLine($"Config: {configPath}");
        AnsiConsole.WriteLine();
    }

    public static void Bar()
    {
        AnsiConsole.Write(new Rule("[bold cyan]CardInBridge[/] — ACR122U → spice2x card bridge").LeftJustified());
        AnsiConsole.WriteLine();
    }

    public static Table MapTable(BridgeConfig cfg)
    {
        var table = new Table()
            .AddColumn(new TableColumn("Name").Width(20))
            .AddColumn(new TableColumn("UID").Width(16))
            .AddColumn(new TableColumn("Code"));

        if (cfg.Cards.Count == 0)
        {
            table.AddRow("[grey](none)[/]", "[grey](none)[/]", "[grey](none)[/]");
        }
        else
        {
            foreach (var card in cfg.Cards)
                table.AddRow(Esc(card.Name), card.Uid, card.Code);
        }

        return table;
    }

    public static string ReaderStatus(BridgeConfig cfg)
    {
        var readers = SmartReader.ReaderPicker.ListReadersSource();
        string reader = SmartReader.ReaderPicker.Pick(cfg.Reader) ?? "(none)";
        return $"Readers: {readers.Count} detected → using [yellow]{reader}[/]";
    }

    public static void PrintSettings(BridgeConfig cfg)
    {
        var table = new Table()
            .AddColumn(new TableColumn("Setting"))
            .AddColumn(new TableColumn("Value"));

        table.AddRow("API host", cfg.ApiHost);
        table.AddRow("API port", cfg.ApiPort.ToString());
        table.AddRow("API password", string.IsNullOrEmpty(cfg.ApiPassword) ? "[grey]<none>[/]" : "*****");
        table.AddRow("Reader", string.IsNullOrEmpty(cfg.Reader) ? "[grey]<auto>[/]" : Esc(cfg.Reader));
        table.AddRow("Player", cfg.Player == 0 ? "P1" : "P2");
        table.AddRow("Default code", string.IsNullOrEmpty(cfg.DefaultCode) ? "[grey]<none>[/]" : cfg.DefaultCode);
        table.AddRow("Reader beep", cfg.MuteBuzzer ? "[yellow]muted[/]" : "[grey]on (default)[/]");
        table.AddRow("Mappings", cfg.Cards.Count.ToString());

        AnsiConsole.Write(table);
    }

    /// <summary>Escapes a string for use inside Spectre markup.</summary>
    public static string Esc(string value) =>
        value.Replace("[", "[[").Replace("]", "]]");
}