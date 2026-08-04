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

    [Fact]
    public void MakeDashboard_ComposesStatusTapsAndLogPanes()
    {
        using var console = new ConsoleScope();
        var log = new LiveLog(5);
        log.Add("[[api]] connected");

        AnsiConsole.Write(BridgeUi.MakeDashboard(log, new Services.BridgeStatus()));

        Assert.Contains("Status", console.Output);
        Assert.Contains("Last tap", console.Output);
        Assert.Contains("Event log", console.Output);
        Assert.Contains("connected", console.Output);
    }

    [Fact]
    public void MakeStatusPanel_ShowsConnectionState()
    {
        using var console = new ConsoleScope();
        var status = new Services.BridgeStatus { ApiConnected = true, LauncherVersion = "2.6.0" };

        AnsiConsole.Write(BridgeUi.MakeStatusPanel(status));

        Assert.Contains("connected", console.Output);
        Assert.Contains("spice2x 2.6.0", console.Output);
    }

    [Fact]
    public void MakeTapsPanel_ShowsLastTapAndRecentHistory()
    {
        using var console = new ConsoleScope();
        var status = new Services.BridgeStatus();
        status.PushTap("04A2B3C4D5E6F7", "Mine", "E0040001ABCDEF12", true, null);

        AnsiConsole.Write(BridgeUi.MakeTapsPanel(status));

        Assert.Contains("Mine", console.Output);
        Assert.Contains("04A2B3C4D5E6F7", console.Output);
        Assert.Contains("E0040001ABCDEF12", console.Output);
        Assert.Contains("inserted OK", console.Output);
    }

    [Fact]
    public void MakeLogPanel_ShowsTimestampsAndColorizedTags()
    {
        using var console = new ConsoleScope();
        var log = new LiveLog(5);
        log.Add("[[tap]] 04A2B3C4D5E6F7 -> E0040001ABCDEF12");

        AnsiConsole.Write(BridgeUi.MakeLogPanel(log));

        Assert.Contains("[tap]", console.Output);
        Assert.Contains("04A2B3C4D5E6F7", console.Output);
    }

    [Fact]
    public void RenderLogLine_ColorizesLeadingTag()
    {
        Assert.Equal("[#e879f9][[tap]][/] 04A2B3C4D5E6F7", BridgeUi.RenderLogLine("[[tap]] 04A2B3C4D5E6F7"));
    }

    [Fact]
    public void RenderLogLine_LeavesUntaggedLinesAlone()
    {
        Assert.Equal("plain line", BridgeUi.RenderLogLine("plain line"));
    }
}
