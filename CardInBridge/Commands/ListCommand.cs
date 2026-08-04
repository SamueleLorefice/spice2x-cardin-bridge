using CardInBridge.SmartReader;
using CardInBridge.Ui;
using Spectre.Console;
using Spectre.Console.Cli;

namespace CardInBridge.Commands;

/// <summary>Lists the detected smart-card readers.</summary>
public sealed class ListCommand : Command<ListCommand.Settings>
{
    public sealed class Settings : BaseSettings
    {
    }

    public sealed override int Execute(CommandContext context, Settings settings)
    {
        Theme.Clear();
        Branding.Bar();

        var readers = ReaderPicker.ListReadersSource();
        if (readers.Count == 0)
        {
            AnsiConsole.MarkupLine(Theme.Err("No smart-card readers detected."));
            return 1;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(Theme.Style(Theme.Border))
            .AddColumn(new TableColumn(new Markup($"[{Theme.Hex(Theme.Grey)}]Reader[/]")))
            .AddColumn(new TableColumn(new Markup($"[{Theme.Hex(Theme.Grey)}]Use[/]")));

        string? picked = ReaderPicker.Pick(settings.LoadBridge().Reader);
        foreach (var reader in readers)
        {
            bool isPicked = string.Equals(reader, picked, StringComparison.Ordinal);
            table.AddRow(
                $"[{Theme.Hex(Theme.Grey)}]{Markup.Escape(reader)}[/]",
                isPicked ? $"[{Theme.Hex(Theme.Green)}]✓ (default)[/]" : "");
        }

        AnsiConsole.Write(table);
        return 0;
    }
}