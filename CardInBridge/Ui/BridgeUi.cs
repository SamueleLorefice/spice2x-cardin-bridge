using CardInBridge.Config;
using CardInBridge.Services;
using Spectre.Console;

namespace CardInBridge.Ui;

/// <summary>Hosts the bridge in a live-updating status panel.</summary>
public static class BridgeUi
{
    public static async Task<int> RunAsync(BridgeConfig cfg, string? logFile, CancellationToken token)
    {
        var log = new LiveLog(30);
        var bridge = new BridgeSession(cfg, line =>
        {
            log.Add(line);
            if (!string.IsNullOrEmpty(logFile))
            {
                try { File.AppendAllText(logFile, StripAnsi(line) + Environment.NewLine); }
                catch { /* logging is best-effort */ }
            }
        });

        var cts = CancellationTokenSource.CreateLinkedTokenSource(token);

        var bridgeTask = bridge.RunAsync(cts.Token);

        await AnsiConsole.Live(MakePanel(log)).StartAsync(async ctx =>
        {
            while (!bridgeTask.IsCompleted)
            {
                ctx.UpdateTarget(MakePanel(log));
                ctx.Refresh();
                try { await Task.Delay(150, cts.Token); }
                catch (OperationCanceledException) { break; }
            }
            ctx.UpdateTarget(MakePanel(log));
            ctx.Refresh();
        });

        return await bridgeTask;
    }

    private static Panel MakePanel(LiveLog log)
    {
        var body = log.Snapshot().Length == 0
            ? new Markup("[grey]starting…[/]")
            : new Markup(string.Join("\n", log.Snapshot()));
        return new Panel(body)
        {
            Header = new PanelHeader("[bold cyan]Bridge[/]"),
            Border = BoxBorder.Rounded,
            Padding = new Padding(2, 0, 2, 0),
        };
    }

    private static readonly System.Text.RegularExpressions.Regex AnsiPattern =
        new(@"(\[\/?\w+(?:\s[\w=#]+)*\]|\[\])", System.Text.RegularExpressions.RegexOptions.Compiled);

    private static string StripAnsi(string line) => AnsiPattern.Replace(line, "");
}