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
        Branding.Bar();

        var readers = ReaderPicker.ListReadersSource();
        if (readers.Count == 0)
        {
            AnsiConsole.MarkupLine("[red]No smart-card readers detected.[/]");
            return 1;
        }

        var table = new Table()
            .AddColumn(new TableColumn("Reader"))
            .AddColumn(new TableColumn("Use"));

        string? picked = ReaderPicker.Pick(settings.LoadBridge().Reader);
        foreach (var reader in readers)
        {
            bool isPicked = string.Equals(reader, picked, StringComparison.Ordinal);
            table.AddRow(Branding.Esc(reader), isPicked ? "[green]✓ (default)[/]" : "");
        }

        AnsiConsole.Write(table);
        return 0;
    }
}