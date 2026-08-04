using CardInBridge.Config;
using CardInBridge.Ui;
using Spectre.Console;

namespace CardInBridge.Tests;

public class BridgeUiTests
{
    [Fact]
    public async Task RunAsync_WithLogFile_WritesStrippedLines()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        using var reader = new ReaderScope(() => new List<string>());

        int rc = await BridgeUi.RunAsync(new BridgeConfig(), dir.ConfigPath, CancellationToken.None);

        Assert.Equal(1, rc);
        Assert.True(File.Exists(dir.ConfigPath));
        Assert.Contains("error] No compatible card reader detected.", File.ReadAllText(dir.ConfigPath));
    }

    [Fact]
    public void StripAnsi_RemovesMarkupTags()
    {
        string result = BridgeUi.StripAnsi("[green]OK[/] [red]bad[/] plain");

        Assert.Equal("OK bad plain", result);
    }

    [Fact]
    public void StripAnsi_LeavesBareTextAlone()
    {
        Assert.Equal("no tags", BridgeUi.StripAnsi("no tags"));
    }

    [Fact]
    public void StripAnsi_RemovesTagWithAttributes()
    {
        Assert.Equal("x", BridgeUi.StripAnsi("[bold cyan]x[/]"));
    }

    [Fact]
    public void StripAnsi_PreservesEscapedLiteralBrackets()
    {
        Assert.Equal("[error] hi x", BridgeUi.StripAnsi("[[error]] hi [red]x[/]"));
    }

    [Fact]
    public void MakePanel_WithEmptyLog_ShowsStartingPlaceholder()
    {
        using var console = new ConsoleScope();
        var log = new LiveLog(5);

        AnsiConsole.Write(BridgeUi.MakePanel(log));

        Assert.Contains("starting", console.Output);
    }

    [Fact]
    public void MakePanel_WithLines_ShowsLatestLines()
    {
        using var console = new ConsoleScope();
        var log = new LiveLog(5);
        log.Add("line one");
        log.Add("line two");

        AnsiConsole.Write(BridgeUi.MakePanel(log));

        Assert.Contains("line one", console.Output);
        Assert.Contains("line two", console.Output);
    }
}
