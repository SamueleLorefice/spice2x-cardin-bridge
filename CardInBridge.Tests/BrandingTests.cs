using CardInBridge.Config;
using CardInBridge.Ui;
using Spectre.Console;

namespace CardInBridge.Tests;

public class BrandingTests
{
    [Fact]
    public void Header_WritesRuleAndConfigPath()
    {
        using var console = new ConsoleScope();

        Branding.Header(@"C:\fake\cardmap.json");

        Assert.Contains("CardInBridge", console.Output);
        Assert.Contains(@"C:\fake\cardmap.json", console.Output);
    }

    [Fact]
    public void Bar_WritesRule()
    {
        using var console = new ConsoleScope();

        Branding.Bar();

        Assert.Contains("CardInBridge", console.Output);
    }

    [Fact]
    public void MarkupEscape_EscapesSquareBrackets()
    {
        Assert.Equal("[[x]]", Markup.Escape("[x]"));
        Assert.Equal("plain", Markup.Escape("plain"));
    }

    [Fact]
    public void MapTable_RendersEmptyConfig()
    {
        using var console = new ConsoleScope();

        AnsiConsole.Write(Branding.MapTable(new BridgeConfig()));

        Assert.Contains("(none)", console.Output);
    }

    [Fact]
    public void MapTable_RendersCards()
    {
        using var console = new ConsoleScope();
        var cfg = new BridgeConfig();
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7", Code = "E0040001ABCDEF12", Name = "Mine" });

        AnsiConsole.Write(Branding.MapTable(cfg));

        Assert.Contains("04A2B3C4D5E6F7", console.Output);
        Assert.Contains("E0040001ABCDEF12", console.Output);
    }

    [Fact]
    public void PrintSettings_RendersAllSettings()
    {
        using var console = new ConsoleScope();
        var cfg = new BridgeConfig
        {
            ApiHost = "10.0.0.1",
            ApiPort = 9000,
            ApiPassword = "hunter2",
            Reader = "ACR122U Reader 0",
            Player = 1,
            DefaultCode = "E0040001ABCDEF12",
            MuteBuzzer = true,
        };
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7", Code = "E0040001ABCDEF12" });

        Branding.PrintSettings(cfg);

        Assert.Contains("10.0.0.1", console.Output);
        Assert.Contains("9000", console.Output);
        Assert.Contains("*****", console.Output);
        Assert.Contains("ACR122U Reader 0", console.Output);
        Assert.Contains("P2", console.Output);
        Assert.Contains("E0040001ABCDEF12", console.Output);
        Assert.Contains("muted", console.Output);
    }

    [Fact]
    public void ReaderStatus_ReportsReaderCountAndPick()
    {
        using var console = new ConsoleScope();
        using var reader = new ReaderScope(() => new List<string> { "ACR122U Reader 0" });

        string status = Branding.ReaderStatus(new BridgeConfig());

        Assert.Contains("Readers: 1 detected", status);
        Assert.Contains("ACR122U Reader 0", status);
    }
}
