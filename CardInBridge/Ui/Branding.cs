using System.Reflection;
using CardInBridge.Config;
using CardInBridge.SmartReader;
using Spectre.Console;

namespace CardInBridge.Ui;

/// <summary>Shared rendering helpers for the console app.</summary>
public static class Branding
{
    /// <summary>Renders the app header and the path of the active config file.</summary>
    public static void Header(string configPath)
    {
        AnsiConsole.Write(AppHeader());
        AnsiConsole.MarkupLine($"   [{Theme.Hex(Theme.Dim)}]config:[/] [{Theme.Hex(Theme.Grey)}]{Markup.Escape(configPath)}[/]");
        AnsiConsole.WriteLine();
    }

    /// <summary>Renders the app header followed by a live summary of the given config.</summary>
    public static void Header(BridgeConfig cfg)
    {
        AnsiConsole.Write(AppHeader());
        AnsiConsole.MarkupLine("   " + StatusStrip(cfg));
        AnsiConsole.WriteLine();
    }

    /// <summary>Renders just the app header.</summary>
    public static void Bar()
    {
        AnsiConsole.Write(AppHeader());
        AnsiConsole.WriteLine();
    }

    public static Table MapTable(BridgeConfig cfg)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(Theme.Style(Theme.Border))
            .AddColumn(new TableColumn(new Markup($"[{Theme.Hex(Theme.Grey)}]Name[/]")).Width(20))
            .AddColumn(new TableColumn(new Markup($"[{Theme.Hex(Theme.Grey)}]UID[/]")).Width(16))
            .AddColumn(new TableColumn(new Markup($"[{Theme.Hex(Theme.Grey)}]Code[/]")).Width(18));

        if (cfg.Cards.Count == 0)
        {
            table.AddRow("[dim](none)[/]", "[dim](none)[/]", "[dim](none)[/]");
        }
        else
        {
            bool alt = false;
            foreach (var card in cfg.Cards)
            {
                string nameColor = alt ? Theme.Hex(Theme.Text) : Theme.Hex(Theme.Grey);
                table.AddRow(
                    $"[{nameColor}]{Esc(card.Name)}[/]",
                    $"[{Theme.Hex(Theme.Cyan)}]{card.Uid}[/]",
                    $"[{Theme.Hex(Theme.Violet)}]{card.Code}[/]");
                alt = !alt;
            }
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
            .Border(TableBorder.Rounded)
            .BorderStyle(Theme.Style(Theme.Border))
            .AddColumn(new TableColumn(new Markup($"[{Theme.Hex(Theme.Grey)}]Setting[/]")).Width(20))
            .AddColumn(new TableColumn(new Markup($"[{Theme.Hex(Theme.Grey)}]Value[/]")));

        table.AddRow("[dim]API host[/]", $"[{Theme.Hex(Theme.Cyan)}]{cfg.ApiHost}[/]");
        table.AddRow("[dim]API port[/]", $"[{Theme.Hex(Theme.Cyan)}]{cfg.ApiPort}[/]");
        table.AddRow("[dim]API password[/]", string.IsNullOrEmpty(cfg.ApiPassword) ? "[dim]<none>[/]" : "[yellow]*****[/]");
        table.AddRow("[dim]Reader[/]", string.IsNullOrEmpty(cfg.Reader) ? "[dim]<auto>[/]" : $"[{Theme.Hex(Theme.Grey)}]{Esc(cfg.Reader)}[/]");
        table.AddRow("[dim]Player[/]", cfg.Player == 0 ? "P1" : "P2");
        table.AddRow("[dim]Default code[/]", string.IsNullOrEmpty(cfg.DefaultCode) ? "[dim]<none>[/]" : $"[{Theme.Hex(Theme.Violet)}]{cfg.DefaultCode}[/]");
        table.AddRow("[dim]Reader beep[/]", cfg.MuteBuzzer ? $"[{Theme.Hex(Theme.Amber)}]muted[/]" : "[dim]on (default)[/]");
        table.AddRow("[dim]Mappings[/]", cfg.Cards.Count.ToString());

        AnsiConsole.Write(table);
    }

    /// <summary>Escapes a string for use inside Spectre markup.</summary>
    public static string Esc(string value) =>
        value.Replace("[", "[[").Replace("]", "]]");

    private static Panel AppHeader(string? subtitle = null)
    {
        var body = new Rows(
            new Markup($"[bold {Theme.Hex(Theme.Cyan)}]CardInBridge[/]  [dim]{VersionTag}[/]"),
            new Markup($"  {Theme.GradientSpan(26)}"),
            new Markup(subtitle ?? $"[{Theme.Hex(Theme.Grey)}]ACR122U → spice2x[/]  [dim]·[/]  [dim]tap to card-in[/]"));

        return new Panel(body)
        {
            Border = BoxBorder.Rounded,
            BorderStyle = Theme.Style(Theme.Border),
            Padding = new Padding(2, 0, 2, 0),
        };
    }

    private static string StatusStrip(BridgeConfig cfg)
    {
        string reader = ReaderPicker.Pick(cfg.Reader) ?? "";
        var parts = new List<string>
        {
            $"{Theme.Dot(true)} [{Theme.Hex(Theme.Cyan)}]{Esc($"{cfg.ApiHost}:{cfg.ApiPort}")}[/]",
            $"[{Theme.Hex(Theme.Grey)}]{PlayerLabel(cfg)}[/]",
            string.IsNullOrEmpty(reader)
                ? $"{Theme.Dot(false)}[dim]no reader[/]"
                : $"{Theme.Dot(true)} [dim]reader[/] [{Theme.Hex(Theme.Grey)}]{Esc(reader)}[/]",
            $"[{Theme.Hex(Theme.Grey)}]{cfg.Cards.Count} mapped[/]",
            string.IsNullOrEmpty(cfg.DefaultCode)
                ? $"[dim]default —[/]"
                : $"[dim]default[/] [{Theme.Hex(Theme.Violet)}]{cfg.DefaultCode}[/]",
        };
        return string.Join($" [dim]│[/] ", parts);
    }

    private static string PlayerLabel(BridgeConfig cfg) => cfg.Player == 0 ? "P1" : "P2";

    private static string VersionTag
    {
        get
        {
            var version = typeof(Branding).Assembly.GetName().Version;
            return version is null ? "dev" : $"v{version.Major}.{version.Minor}.{version.Build}";
        }
    }
}
