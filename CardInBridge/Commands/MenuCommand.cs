using CardInBridge.Config;
using CardInBridge.Services;
using CardInBridge.SmartReader;
using CardInBridge.Ui;
using Spectre.Console;
using Spectre.Console.Cli;

namespace CardInBridge.Commands;

/// <summary>
/// The default command: an interactive management menu (also reachable explicitly for
/// convenience via <c>menu</c> semantics, though the other commands are the primary path).
/// </summary>
public sealed class MenuCommand : AsyncCommand<MenuCommand.Settings>
{
    public sealed class Settings : BaseSettings
    {
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        var cfg = settings.LoadBridge();
        var cts = new CancellationTokenSource();

        bool quit = false;
        while (!quit)
        {
            Theme.Clear();
            Branding.Bar();
            AnsiConsole.Write(Branding.MapTable(cfg));
            AnsiConsole.WriteLine();

            var choice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title($"[{Theme.Hex(Theme.Grey)}]What do you want to do?[/]")
                    .HighlightStyle(Theme.Style(Theme.Cyan, Decoration.Bold))
                    .AddChoices(
                        "Start bridge (tap to card-in)",
                        "Add / assign a card",
                        "Remove a mapping",
                        "Edit settings",
                        "Test: read a card",
                        "List card readers",
                        "Quit"));

            switch (choice)
            {
                case "Start bridge (tap to card-in)":
                    Theme.Clear();
                    await BridgeUi.RunAsync(cfg, null, cts.Token);
                    break;
                case "Add / assign a card":
                    return AddCard(cfg, settings);
                case "Remove a mapping":
                    return RemoveCard(cfg, settings);
                case "Edit settings":
                    ConfigEditor.Edit(cfg);
                    if (!ConfigStore.Save(cfg, settings.Config))
                        return 1;
                    cfg = settings.LoadBridge();
                    break;
                case "Test: read a card":
                    TestRead(cfg);
                    break;
                case "List card readers":
                    ShowReaders();
                    break;
                default:
                    quit = true;
                    break;
            }
        }
        return 0;
    }

    private static int AddCard(BridgeConfig cfg, Settings settings)
    {
        string? reader = ReaderPicker.Pick(cfg.Reader);
        if (reader is null)
        {
            AnsiConsole.MarkupLine(Theme.Err("No card reader detected."));
            return 1;
        }

        AnsiConsole.MarkupLine($"Reader: [{Theme.Hex(Theme.Cyan)}]{reader}[/]");
        AnsiConsole.MarkupLine($"Place the card on the reader now (30s), or press Enter to type the UID manually.");

        string? uid = null;
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            if (Console.KeyAvailable)
            {
                Console.ReadLine();
                uid = AnsiConsole.Ask<string>("UID (Enter to cancel):");
                if (string.IsNullOrEmpty(uid))
                    return 0;
                uid = BridgeConfig.NormalizeUid(uid);
                break;
            }
            uid = ReaderPicker.ReadUidSource(reader);
            if (uid is not null)
                break;
            Thread.Sleep(250);
        }

        if (uid is null)
        {
            AnsiConsole.MarkupLine(Theme.Info("No card detected within 30s."));
            return 0;
        }

        AnsiConsole.MarkupLine($"UID: [{Theme.Hex(Theme.Green)}]{uid}[/]");

        string code = AnsiConsole.Ask<string>("Target E004 code (16 hex):").Trim().ToUpperInvariant();
        if (!BridgeConfig.IsValidCode(code))
        {
            AnsiConsole.MarkupLine(Theme.Err("Invalid code — must be 16 hex characters. Aborting."));
            return 1;
        }

        string name = AnsiConsole.Ask<string>("Name (optional, Enter to skip):").Trim();

        var existing = cfg.FindByUid(uid);
        if (existing is not null)
            AnsiConsole.MarkupLine($"{Theme.Warn("Replacing existing mapping")} {existing.Code} ({Markup.Escape(existing.Name)}) for {uid}.");

        cfg.RemoveByUid(uid);
        cfg.Cards.Add(new CardEntry { Uid = uid, Code = code, Name = name });
        if (!ConfigStore.Save(cfg, settings.Config))
            return 1;

        AnsiConsole.MarkupLine($"Saved: [{Theme.Hex(Theme.Cyan)}]{uid}[/] -> [{Theme.Hex(Theme.Violet)}]{code}[/]");
        return 0;
    }

    private static int RemoveCard(BridgeConfig cfg, Settings settings)
    {
        if (cfg.Cards.Count == 0)
        {
            AnsiConsole.MarkupLine(Theme.Info("No mappings yet."));
            return 0;
        }

        var choice = AnsiConsole.Prompt(
            new SelectionPrompt<CardEntry>()
                .Title("Select a mapping to remove")
                .AddChoices(cfg.Cards)
                .UseConverter(c => $"{Markup.Escape(c.Name)}  {c.Uid}  ->  {c.Code}"));

        cfg.RemoveByUid(choice.Uid);
        if (!ConfigStore.Save(cfg, settings.Config))
            return 1;
        AnsiConsole.MarkupLine(Theme.Ok("Removed."));
        return 0;
    }

    private static void ShowReaders()
    {
        var readers = ReaderPicker.ListReadersSource();
        if (readers.Count == 0)
        {
            AnsiConsole.MarkupLine(Theme.Err("No smart-card readers detected."));
            return;
        }
        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(Theme.Style(Theme.Border))
            .AddColumn(new TableColumn(new Markup($"[{Theme.Hex(Theme.Grey)}]Reader[/]")));
        foreach (var reader in readers)
            table.AddRow($"[{Theme.Hex(Theme.Grey)}]{Markup.Escape(reader)}[/]");
        AnsiConsole.Write(table);
    }

    private static void TestRead(BridgeConfig cfg)
    {
        string? reader = ReaderPicker.Pick(cfg.Reader);
        if (reader is null)
        {
            AnsiConsole.MarkupLine(Theme.Err("No card reader detected."));
            return;
        }

        AnsiConsole.MarkupLine($"Reader: [{Theme.Hex(Theme.Cyan)}]{reader}[/]");
        AnsiConsole.MarkupLine("Tap a card (30s timeout)…");

        string? uid = AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .Start("Waiting for card…", _ => ReaderPicker.WaitForCard(reader, 30));

        if (uid is null)
        {
            AnsiConsole.MarkupLine(Theme.Info("No card detected within 30s."));
            return;
        }

        AnsiConsole.MarkupLine($"UID: [{Theme.Hex(Theme.Green)}]{uid}[/]");
        var match = cfg.FindByUid(uid);
        AnsiConsole.MarkupLine(match is null
            ? Theme.Info("No mapping for this card yet.")
            : $"Maps to: [{Theme.Hex(Theme.Violet)}]{match.Code}[/] ({Markup.Escape(match.Name)})");
    }
}