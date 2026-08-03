using CardInBridge.Config;
using Spectre.Console;

namespace CardInBridge.Services;

/// <summary>Interactive editor for <see cref="BridgeConfig"/> connection/settings fields.</summary>
public static class ConfigEditor
{
    /// <summary>Prompts the user for each setting and returns the updated config.</summary>
    public static BridgeConfig Edit(BridgeConfig cfg)
    {
        cfg.ApiHost = AnsiConsole.Ask("API host", cfg.ApiHost);
        cfg.ApiPort = AnsiConsole.Ask("API port", cfg.ApiPort);

        string currentPassword = cfg.ApiPassword;
        cfg.ApiPassword = AnsiConsole.Prompt(
            new TextPrompt<string>("API password (blank to keep):")
                .AllowEmpty()
                .Secret());
        if (string.IsNullOrEmpty(cfg.ApiPassword))
            cfg.ApiPassword = currentPassword;

        string readerLabel = string.IsNullOrEmpty(cfg.Reader) ? "<auto>" : cfg.Reader;
        cfg.Reader = AnsiConsole.Prompt(
            new TextPrompt<string>($"Reader ({Markup.Escape(readerLabel)}) (blank = auto):")
                .AllowEmpty());

        cfg.Player = AnsiConsole.Prompt(
            new SelectionPrompt<int>()
                .Title("Player")
                .AddChoices(0, 1)
                .UseConverter(p => p == 0 ? "P1" : "P2"));

        cfg.MuteBuzzer = AnsiConsole.Prompt(
            new SelectionPrompt<bool>()
                .Title("Reader beep on card detection")
                .AddChoices(true, false)
                .UseConverter(m => m ? "Mute (silent)" : "On (default beep)"));

        string currentDefault = cfg.DefaultCode;
        string defaultLabel = string.IsNullOrEmpty(currentDefault) ? "<none>" : currentDefault;
        string defaultCode = AnsiConsole.Prompt(
            new TextPrompt<string>($"Default code ({Markup.Escape(defaultLabel)}) (16 hex or blank for none):")
                .AllowEmpty());

        if (!string.IsNullOrEmpty(defaultCode))
        {
            if (!BridgeConfig.IsValidCode(defaultCode))
                AnsiConsole.MarkupLine("[red]Invalid code; leaving the default unchanged.[/]");
            else
                cfg.DefaultCode = defaultCode.ToUpperInvariant();
        }

        return cfg;
    }
}