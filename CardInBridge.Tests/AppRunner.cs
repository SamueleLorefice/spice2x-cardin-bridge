using CardInBridge.Commands;
using Spectre.Console;
using Spectre.Console.Cli;

namespace CardInBridge.Tests;

/// <summary>Boots the real CommandApp (mirroring Program.cs) so commands are tested end-to-end.</summary>
internal static class AppRunner
{
    public static async Task<int> Run(params string[] args)
    {
        var app = new CommandApp<MenuCommand>();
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
            config.SetExceptionHandler((ex, _) =>
            {
                AnsiConsole.MarkupLine($"[red]{Markup.Escape(ex.ToString())}[/]");
                return -1;
            });
        });
        return await app.RunAsync(args);
    }
}
