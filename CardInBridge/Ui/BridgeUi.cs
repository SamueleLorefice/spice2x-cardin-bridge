using System.Text.RegularExpressions;
using CardInBridge.Config;
using CardInBridge.Services;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace CardInBridge.Ui;

/// <summary>Hosts the bridge in a live-updating status dashboard.</summary>
public static class BridgeUi
{
    public static async Task<int> RunAsync(BridgeConfig cfg, string? logFile, CancellationToken token)
    {
        var log = new LiveLog(50);
        var bridge = new BridgeSession(cfg, line =>
        {
            log.Add(line);
            if (!string.IsNullOrEmpty(logFile))
            {
                try { File.AppendAllText(logFile, StripAnsi(line) + Environment.NewLine); }
                catch (Exception ex) { log.Add($"[[bridge]] log file write failed: {Markup.Escape(ex.Message)}"); }
            }
        });

        var cts = CancellationTokenSource.CreateLinkedTokenSource(token);

        var bridgeTask = bridge.RunAsync(cts.Token);

        await AnsiConsole.Live(MakeDashboard(log, bridge.Status)).StartAsync(async ctx =>
        {
            while (!bridgeTask.IsCompleted)
            {
                try
                {
                    ctx.UpdateTarget(MakeDashboard(log, bridge.Status));
                    ctx.Refresh();
                }
                catch (Exception ex)
                {
                    // A rendering hiccup must never take the bridge down: fall back to the
                    // simple log panel and keep running.
                    log.Add($"[[bridge]] dashboard render failed: {Markup.Escape(ex.Message)}");
                    try
                    {
                        ctx.UpdateTarget(MakePanel(log));
                        ctx.Refresh();
                    }
                    catch (Exception fallbackEx)
                    {
                        log.Add($"[[bridge]] dashboard fallback failed: {Markup.Escape(fallbackEx.Message)}");
                    }
                }

                try { await Task.Delay(150, cts.Token); }
                catch (OperationCanceledException) { break; }
            }
            ctx.UpdateTarget(MakeDashboard(log, bridge.Status));
            ctx.Refresh();
        });

        return await bridgeTask;
    }

    /// <summary>Composes the live dashboard: status + last-tap panes over the event log.</summary>
    internal static IRenderable MakeDashboard(LiveLog log, BridgeStatus status)
    {
        var top = new Columns(MakeStatusPanel(status), MakeTapsPanel(status));
        return new Rows(top, MakeLogPanel(log, FitLogLines(top)));
    }

    /// <summary>
    /// Budgets the event log to the visible console height so the panes above it never
    /// scroll out of view.
    /// </summary>
    private static int FitLogLines(IRenderable top)
    {
        try
        {
            int height = AnsiConsole.Profile.Height;
            if (height <= 0)
                height = 24;
            height = Math.Min(height, 40);
            return Math.Clamp(height - MeasureHeight(top) - LogChrome, MinLogLines, MaxLogLines);
        }
        catch
        {
            return MaxLogLines / 2;
        }
    }

    private static int MeasureHeight(IRenderable renderable)
    {
        var options = RenderOptions.Create(AnsiConsole.Console, AnsiConsole.Console.Profile.Capabilities);
        int width = Math.Max(80, AnsiConsole.Profile.Width);
        int lines = 1;
        foreach (var segment in renderable.Render(options, width))
        {
            if (segment.IsLineBreak)
                lines++;
        }
        return lines;
    }

    internal static Panel MakeStatusPanel(BridgeStatus status)
    {
        var table = new Table()
            .Border(TableBorder.None)
            .HideHeaders()
            .AddColumn(new TableColumn("label").Width(12))
            .AddColumn(new TableColumn("value"));

        string api = status.ApiConnected
            ? Theme.Ok("connected")
            : status.ApiError is null
                ? $"[{Theme.Hex(Theme.Dim)}]connecting…[/]"
                : Theme.Err(Markup.Escape(status.ApiError));

        table.AddRow($"{Theme.Dot(status.ApiConnected)} [{Theme.Hex(Theme.Grey)}]API[/]", api);
        if (!string.IsNullOrEmpty(status.LauncherVersion))
            table.AddRow("  [dim]launcher[/]", $"[{Theme.Hex(Theme.Grey)}]spice2x {Markup.Escape(status.LauncherVersion)}[/]");
        else if (!string.IsNullOrEmpty(status.ApiEndPoint))
            table.AddRow("  [dim]endpoint[/]", $"[{Theme.Hex(Theme.Grey)}]{Markup.Escape(status.ApiEndPoint)}[/]");
        table.AddRow($"{Theme.Dot(!string.IsNullOrEmpty(status.Reader))} [{Theme.Hex(Theme.Grey)}]Reader[/]", Markup.Escape(status.Reader ?? "(none)"));
        table.AddRow($"{Theme.Dot(!status.BuzzerMuted)} [{Theme.Hex(Theme.Grey)}]Buzzer[/]", status.BuzzerMuted ? $"[{Theme.Hex(Theme.Amber)}]muted[/]" : $"[{Theme.Hex(Theme.Grey)}]on (default)[/]");
        table.AddRow(" [dim]Player[/]", status.Player == 0 ? "P1" : "P2");
        table.AddRow(" [dim]Mappings[/]", status.MappingCount.ToString());
        table.AddRow(" [dim]Uptime[/]", Uptime(status));
        table.AddRow(" [dim]Taps[/]", status.TapCount.ToString());

        return new Panel(table)
        {
            Header = new PanelHeader($"[bold {Theme.Hex(Theme.Cyan)}]Status[/]"),
            Border = BoxBorder.Rounded,
            BorderStyle = Theme.Style(Theme.Border),
            Padding = new Padding(1, 1, 1, 1),
        };
    }

    internal static Panel MakeTapsPanel(BridgeStatus status)
    {
        var lines = new List<string>();
        var last = status.LastTap;

        if (last is null)
        {
            lines.Add($"[{Theme.Hex(Theme.Dim)}]no card tapped yet — place a card on the reader[/]");
        }
        else
        {
            lines.Add($" [dim]card[/]    {Markup.Escape(last.Name ?? "(unnamed)")}");
            lines.Add($" [dim]UID[/]     [{Theme.Hex(Theme.Cyan)}]{Markup.Escape(last.Uid ?? "")}[/]");
            lines.Add("            [dim]↓[/]");
            lines.Add($" [dim]code[/]    [{Theme.Hex(Theme.Violet)}]{Markup.Escape(last.Code ?? "")}[/]");
            lines.Add($" [dim]result[/]  {(last.Ok ? Theme.Ok("inserted OK") : Theme.Err(Markup.Escape(last.Message ?? "failed")))}");
        }

        if (status.RecentTaps.Count > 0)
        {
            lines.Add($"[{Theme.Hex(Theme.Dim)}]── recent ──[/]");
            foreach (var tap in status.RecentTaps)
            {
                string mark = tap.Ok ? Theme.Ok("") : Theme.Err("");
                string code = string.IsNullOrEmpty(tap.Code) ? "" : $"[{Theme.Hex(Theme.Violet)}]{Markup.Escape(tap.Code)}[/]";
                string message = tap.Ok ? "" : $" {Markup.Escape(tap.Message ?? "")}";
                lines.Add($" {mark} {Markup.Escape(ShortUid(tap.Uid))}  {code}{message}");
            }
        }

        return new Panel(new Markup(string.Join("\n", lines)))
        {
            Header = new PanelHeader($"[bold {Theme.Hex(Theme.Cyan)}]Last tap[/]"),
            Border = BoxBorder.Rounded,
            BorderStyle = Theme.Style(Theme.Border),
            Padding = new Padding(1, 1, 1, 1),
        };
    }

    internal static Panel MakeLogPanel(LiveLog log, int? maxLines = null)
    {
        var entries = log.SnapshotWithTime();
        int limit = maxLines ?? MaxLogLines;
        if (entries.Length > limit)
            entries = entries[(entries.Length - limit)..];

        string body = entries.Length == 0
            ? $"[{Theme.Hex(Theme.Dim)}]starting…[/]"
            : string.Join("\n", entries.Select(e => $"[{Theme.Hex(Theme.Dim)}]{e.At:HH:mm:ss}[/]  {RenderLogLine(e.Line)}"));

        return new Panel(new Markup(body))
        {
            Header = new PanelHeader($"[bold {Theme.Hex(Theme.Cyan)}]Event log[/]"),
            Border = BoxBorder.Rounded,
            BorderStyle = Theme.Style(Theme.Border),
            Padding = new Padding(2, 0, 2, 0),
        };
    }

    internal static Panel MakePanel(LiveLog log)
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

    internal static string RenderLogLine(string line)
    {
        var match = TagPattern.Match(line);
        if (!match.Success)
            return line;
        string tag = match.Groups["tag"].Value;
        return $"[{Theme.TagColor(tag)}][[{tag}]][/]{match.Groups["rest"].Value}";
    }

    private static string Uptime(BridgeStatus status)
    {
        var elapsed = DateTime.UtcNow - status.StartedAt;
        return $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
    }

    private const int MaxLogLines = 14;
    private const int MinLogLines = 3;
    private const int LogChrome = 4;

    private static string ShortUid(string? uid) =>
        string.IsNullOrEmpty(uid) ? "(none)" : uid.Length > 6 ? uid[..6] + "…" : uid;

    private static readonly Regex TagPattern = new(
        @"^\[\[(?<tag>[a-z]+)\]\](?<rest>.*)$",
        RegexOptions.Compiled);

    private static readonly Regex AnsiPattern = new(
        @"\[\/?(?:\w+(?:\s[\w=#]+)*)?\]",
        RegexOptions.Compiled);

    internal static string StripAnsi(string line)
    {
        // Protect escaped literal brackets ([[..]]), strip real markup tags, then restore.
        line = line.Replace("[[", "\u0001").Replace("]]", "\u0002");
        line = AnsiPattern.Replace(line, "");
        return line.Replace("\u0001", "[").Replace("\u0002", "]");
    }
}
