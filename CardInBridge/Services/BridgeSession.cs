using CardInBridge.Config;
using CardInBridge.SmartReader;
using Spice2x.Api;
using Spectre.Console;

namespace CardInBridge.Services;

/// <summary>Abstraction over the spice2x card-insert call so the bridge logic is testable.</summary>
internal interface ICardInserter : IAsyncDisposable
{
    Task InsertAsync(int player, string code, CancellationToken ct);

    Task RefreshSessionAsync(CancellationToken ct);

    Task<string> ProbeAsync(CancellationToken ct);
}

/// <summary>Default <see cref="ICardInserter"/> backed by a real <see cref="SpiceClient"/>.</summary>
internal sealed class SpiceClientInserter : ICardInserter
{
    private readonly SpiceClient _client;

    public SpiceClientInserter(SpiceClient client) => _client = client;

    public Task InsertAsync(int player, string code, CancellationToken ct) =>
        _client.Card.InsertAsync(player, code, ct);

    public Task RefreshSessionAsync(CancellationToken ct) => _client.RefreshSessionAsync(ct);

    public async Task<string> ProbeAsync(CancellationToken ct)
    {
        var launcher = await _client.Info.GetLauncherAsync(ct);
        return launcher.Version;
    }

    public ValueTask DisposeAsync() => _client.DisposeAsync();
}

/// <summary>
/// Runs the card-in bridge: watches the reader and, on each tap, maps the physical card
/// UID to an e-AMUSEMENT code and inserts it into the game through the spice2x API.
/// </summary>
public sealed class BridgeSession
{
    private readonly BridgeConfig _cfg;
    private readonly Action<string> _log;
    private readonly Func<BridgeConfig, ICardInserter> _clientFactory;
    private readonly Func<string, Action<string>, ICardMonitor> _monitorFactory;
    private readonly BridgeStatus _status = new();

    public BridgeSession(BridgeConfig cfg, Action<string> log)
        : this(cfg, log, null, null)
    {
    }

    internal BridgeSession(
        BridgeConfig cfg,
        Action<string> log,
        Func<BridgeConfig, ICardInserter>? clientFactory,
        Func<string, Action<string>, ICardMonitor>? monitorFactory)
    {
        _cfg = cfg;
        _log = log;
        _clientFactory = clientFactory ?? DefaultClientFactory;
        _monitorFactory = monitorFactory ?? DefaultMonitorFactory;
    }

    internal static ICardInserter DefaultClientFactory(BridgeConfig cfg)
    {
        var client = new SpiceClient(cfg.ApiHost, cfg.ApiPort, string.IsNullOrEmpty(cfg.ApiPassword) ? null : cfg.ApiPassword);
        return new SpiceClientInserter(client);
    }

    private static ICardMonitor DefaultMonitorFactory(string reader, Action<string> log) =>
        new CardMonitor(reader, log);

    /// <summary>Live bridge state, polled by the TUI dashboard renderer.</summary>
    public BridgeStatus Status => _status;

    public async Task<int> RunAsync(CancellationToken ct)
    {
        string? reader = ReaderPicker.Pick(_cfg.Reader);
        if (reader is null)
        {
            var readers = ReaderPicker.ListReadersSource();
            _status.Running = false;
            _log("[[error]] No compatible card reader detected.");
            foreach (var r in readers)
                _log($"  - {r}");
            _log("Set one in the config ('reader') or run the settings command.");
            return 1;
        }

        _status.ApiEndPoint = $"{_cfg.ApiHost}:{_cfg.ApiPort}";
        _status.Reader = reader;
        _status.BuzzerMuted = _cfg.MuteBuzzer;
        _status.Player = _cfg.Player;
        _status.MappingCount = _cfg.Cards.Count;
        _status.DefaultCode = string.IsNullOrEmpty(_cfg.DefaultCode) ? null : _cfg.DefaultCode;

        await using var client = _clientFactory(_cfg);

        _log($"Reader : [yellow]{Markup.Escape(reader)}[/]");
        _log($"API    : {_cfg.ApiHost}:{_cfg.ApiPort}{(string.IsNullOrEmpty(_cfg.ApiPassword) ? "" : " (password set)")}");
        _log($"Player : {(_cfg.Player == 0 ? "P1" : "P2")}");
        _log($"Cards  : {_cfg.Cards.Count} mapped, default={(string.IsNullOrEmpty(_cfg.DefaultCode) ? "<none>" : _cfg.DefaultCode)}");
        _log($"Buzzer : {(_cfg.MuteBuzzer ? "[yellow]muted[/]" : "[grey]on (default)[/]")}");
        _log("");

        _log("[[api]] connecting…");
        try
        {
            if (!string.IsNullOrEmpty(_cfg.ApiPassword))
            {
                await client.RefreshSessionAsync(ct);
                _log("[[api]] [green]session refreshed[/]");
            }

            string version = await client.ProbeAsync(ct);
            _status.ApiConnected = true;
            _status.ApiError = null;
            _status.LauncherVersion = string.IsNullOrEmpty(version) ? null : version;
            _log(string.IsNullOrEmpty(version)
                ? "[[api]] [green]connected[/] (spice2x launcher version unknown)"
                : $"[[api]] [green]connected[/] — spice2x launcher [bold]{Markup.Escape(version)}[/]");
        }
        catch (SpiceApiException ex)
        {
            _status.ApiConnected = false;
            _status.ApiError = ex.Message;
            _log($"[[api]] [yellow]responded, but reported[/]: {Markup.Escape(ex.Message)}");
        }
        catch (SpiceConnectionException ex)
        {
            _status.ApiConnected = false;
            _status.ApiError = ex.Message;
            _log($"[[api]] [red]could not reach spice2x[/]: {Markup.Escape(ex.Message)}");
            _log("  Make sure spice2x is running with [cyan]-api[/] and the host/port/password are correct.");
        }
        catch (Exception ex)
        {
            _status.ApiConnected = false;
            _status.ApiError = ex.Message;
            _log($"[[api]] [red]unexpected error[/]: {Markup.Escape(ex.Message)}");
        }
        _log("");

        if (_cfg.MuteBuzzer)
        {
            var (ok, detail) = WinSCard.SetCardDetectionBuzz(reader, enabled: false);
            _log(ok
                ? $"[green]{detail}[/]"
                : $"[yellow]{detail}[/]");
            _log("");
        }
        _log("Bridge running. [bold]Tap a card[/] on the reader. Ctrl+C to stop.");

        using var monitor = _monitorFactory(reader, _log);

        try
        {
            await monitor.RunAsync(
                onCard: (uid, token) => HandleTapAsync(client, uid, token),
                onRemoved: () => { },
                ct);
        }
        catch (OperationCanceledException)
        {
        }

        _status.Running = false;
        _log("[[bridge]] stopped.");
        return 0;
    }

    internal async Task HandleTapAsync(ICardInserter client, string? uid, CancellationToken ct)
    {
        if (uid is null)
        {
            _status.PushTap(null, null, null, false, "UID could not be read");
            _log("[[tap]] card detected, but its UID could not be read.");
            return;
        }

        var entry = _cfg.FindByUid(uid);
        string? code = entry?.Code;
        string? name = entry?.Name;
        if (code is null && !string.IsNullOrEmpty(_cfg.DefaultCode))
        {
            code = _cfg.DefaultCode;
            _log($"[[tap]] UID {uid} (no mapping → using default) -> {Markup.Escape(code)}");
        }
        else if (code is null)
        {
            _status.PushTap(uid, name, null, false, "no mapping and no default");
            _log($"[[tap]] UID {uid} has no mapping and no default → nothing inserted. Add it via [cyan]add[/].");
            return;
        }
        else
        {
            _log($"[[tap]] UID {uid} ({Markup.Escape(entry!.Name)}) -> {Markup.Escape(code)}");
        }

        try
        {
            _log($"[[api]] inserting {Markup.Escape(code)} → P{_cfg.Player + 1}…");
            await client.InsertAsync(_cfg.Player, code, ct);
            _status.PushTap(uid, name, code, true, null);
            _log($"[[api]] inserted {Markup.Escape(code)} [green]OK[/]");
        }
        catch (SpiceApiException ex)
        {
            _status.PushTap(uid, name, code, false, ex.Message);
            _log($"[[api]] server rejected insert: {Markup.Escape(ex.Message)}");
        }
        catch (SpiceConnectionException ex)
        {
            _status.PushTap(uid, name, code, false, ex.Message);
            _log($"[red]insert failed[/]: {Markup.Escape(ex.Message)}");
        }
        catch (Exception ex)
        {
            _status.PushTap(uid, name, code, false, ex.Message);
            _log($"[red]insert failed[/]: {Markup.Escape(ex.Message)}");
        }
    }
}