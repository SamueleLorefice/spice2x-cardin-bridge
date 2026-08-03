using CardInBridge.Config;
using CardInBridge.SmartReader;
using Spice2x.Api;
using Spectre.Console;

namespace CardInBridge.Services;

/// <summary>
/// Runs the card-in bridge: watches the reader and, on each tap, maps the physical card
/// UID to an e-AMUSEMENT code and inserts it into the game through the spice2x API.
/// </summary>
public sealed class BridgeSession
{
    private readonly BridgeConfig _cfg;
    private readonly Action<string> _log;

    public BridgeSession(BridgeConfig cfg, Action<string> log)
    {
        _cfg = cfg;
        _log = log;
    }

    public async Task<int> RunAsync(CancellationToken ct)
    {
        string? reader = ReaderPicker.Pick(_cfg.Reader);
        if (reader is null)
        {
            var readers = WinSCard.ListReaders();
            _log("[error] No compatible card reader detected.");
            foreach (var r in readers)
                _log($"  - {r}");
            _log("Set one in the config ('reader') or run the settings command.");
            return 1;
        }

        string password = string.IsNullOrEmpty(_cfg.ApiPassword) ? "" : _cfg.ApiPassword;
        await using var client = new SpiceClient(_cfg.ApiHost, _cfg.ApiPort, password.Length == 0 ? null : password);

        _log($"Reader : [yellow]{Markup.Escape(reader)}[/]");
        _log($"API    : {_cfg.ApiHost}:{_cfg.ApiPort}{(password.Length == 0 ? "" : " (password set)")}");
        _log($"Player : {(_cfg.Player == 0 ? "P1" : "P2")}");
        _log($"Cards  : {_cfg.Cards.Count} mapped, default={(string.IsNullOrEmpty(_cfg.DefaultCode) ? "<none>" : _cfg.DefaultCode)}");
        _log($"Buzzer : {(_cfg.MuteBuzzer ? "[yellow]muted[/]" : "[grey]on (default)[/]")}");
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

        using var monitor = new CardMonitor(reader, _log);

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

        _log("[bridge] stopped.");
        return 0;
    }

    private async Task HandleTapAsync(SpiceClient client, string? uid, CancellationToken ct)
    {
        if (uid is null)
        {
            _log("[tap] card detected, but its UID could not be read.");
            return;
        }

        var entry = _cfg.FindByUid(uid);
        string? code = entry?.Code;
        if (code is null && !string.IsNullOrEmpty(_cfg.DefaultCode))
        {
            code = _cfg.DefaultCode;
            _log($"[tap] UID {uid} (no mapping → using default) -> {Markup.Escape(code)}");
        }
        else if (code is null)
        {
            _log($"[tap] UID {uid} has no mapping and no default → nothing inserted. Add it via [cyan]add[/].");
            return;
        }
        else
        {
            _log($"[tap] UID {uid} ({Markup.Escape(entry!.Name)}) -> {Markup.Escape(code)}");
        }

        try
        {
            await client.Card.InsertAsync(_cfg.Player, code, ct);
            _log($"[api] inserted {Markup.Escape(code)} [green]OK[/]");
        }
        catch (SpiceApiException ex)
        {
            _log($"[api] server rejected insert: {ex.Message}");
        }
        catch (SpiceConnectionException ex)
        {
            _log($"[red]insert failed[/]: {ex.Message}");
        }
        catch (Exception ex)
        {
            _log($"[red]insert failed[/]: {ex.Message}");
        }
    }
}