using System.Reflection;
using CardInBridge.Config;
using CardInBridge.Services;
using CardInBridge.SmartReader;
using Spice2x.Api;

namespace CardInBridge.Tests;

public class BridgeSessionTests
{
    private sealed class FakeInserter : ICardInserter
    {
        public List<(int Player, string Code)> Inserts { get; } = new();
        public Exception? Exception { get; set; }
        public string ProbeResult { get; set; } = "2.6.0";
        public Exception? ProbeException { get; set; }
        public Exception? RefreshException { get; set; }
        public bool Refreshed { get; private set; }

        public Task InsertAsync(int player, string code, CancellationToken ct)
        {
            if (Exception is not null)
                throw Exception;
            Inserts.Add((player, code));
            return Task.CompletedTask;
        }

        public Task RefreshSessionAsync(CancellationToken ct)
        {
            if (RefreshException is not null)
                throw RefreshException;
            Refreshed = true;
            return Task.CompletedTask;
        }

        public Task<string> ProbeAsync(CancellationToken ct)
        {
            if (ProbeException is not null)
                throw ProbeException;
            return Task.FromResult(ProbeResult);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeMonitor : ICardMonitor
    {
        public string Reader { get; }

        public FakeMonitor(string reader, Action<string> log) => Reader = reader;

        public string? Uid { get; set; } = "04A2B3C4D5E6F7";

        public async Task RunAsync(Func<string?, CancellationToken, Task> onCard, Action onRemoved, CancellationToken token)
        {
            await onCard(Uid, token);
            onRemoved();
        }

        public void Dispose()
        {
        }
    }

    private sealed class CancellingMonitor : ICardMonitor
    {
        public string Reader { get; }

        public CancellingMonitor(string reader, Action<string> log) => Reader = reader;

        public Task RunAsync(Func<string?, CancellationToken, Task> onCard, Action onRemoved, CancellationToken token) =>
            Task.FromException(new OperationCanceledException(token));

        public void Dispose()
        {
        }
    }

    private static BridgeSession CreateSession(
        BridgeConfig cfg,
        List<string> log,
        ICardInserter? inserter = null,
        Func<string, Action<string>, ICardMonitor>? monitorFactory = null)
    {
        return new BridgeSession(cfg, log.Add, inserter is null ? null : _ => inserter, monitorFactory);
    }

    private static Exception NewSpiceApiException()
    {
        var ctor = typeof(SpiceApiException).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            new[] { typeof(string), typeof(string), typeof(long), typeof(IReadOnlyList<string>) },
            modifiers: null)!;
        return (SpiceApiException)ctor.Invoke(new object[] { "card", "insert", 1L, new[] { "rejected" } });
    }

    private static void AssertLogged(List<string> log, string substring) =>
        Assert.Contains(log, line => line.Contains(substring));

    [Fact]
    public async Task RunAsync_NoReader_LogsErrorAndReturnsOne()
    {
        using var reader = new ReaderScope(() => new List<string>());
        var log = new List<string>();
        var session = CreateSession(new BridgeConfig(), log);

        int rc = await session.RunAsync(CancellationToken.None);

        Assert.Equal(1, rc);
        AssertLogged(log, "[[error]] No compatible card reader detected.");
        AssertLogged(log, "Set one in the config");
    }

    [Fact]
    public async Task RunAsync_NoReader_ButReadersListed_LogsEach()
    {
        using var reader = new ReaderScope(() => new List<string> { "One", "Two" });
        var log = new List<string>();
        var session = CreateSession(new BridgeConfig(), log);

        int rc = await session.RunAsync(CancellationToken.None);

        Assert.Equal(1, rc);
        AssertLogged(log, "  - One");
        AssertLogged(log, "  - Two");
    }

    [Fact]
    public async Task RunAsync_WithReader_TapsCardAndInserts()
    {
        using var reader = new ReaderScope(() => new List<string> { "ACR122U Reader 0" });
        var log = new List<string>();
        var inserter = new FakeInserter();
        var cfg = new BridgeConfig();
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7", Code = "E0040001ABCDEF12", Name = "Mine" });
        var session = CreateSession(cfg, log, inserter, (r, l) => new FakeMonitor(r, l));

        int rc = await session.RunAsync(CancellationToken.None);

        Assert.Equal(0, rc);
        var insert = Assert.Single(inserter.Inserts);
        Assert.Equal(0, insert.Player);
        Assert.Equal("E0040001ABCDEF12", insert.Code);
        AssertLogged(log, "connected");
        AssertLogged(log, "[[api]] inserted");
        AssertLogged(log, "[[bridge]] stopped.");
    }

    [Fact]
    public async Task RunAsync_ProbeConnectionFailure_IsLoggedClearly()
    {
        using var reader = new ReaderScope(() => new List<string> { "ACR122U Reader 0" });
        var log = new List<string>();
        var inserter = new FakeInserter { ProbeException = new SpiceConnectionException("connection refused") };
        var session = CreateSession(new BridgeConfig(), log, inserter, (r, l) => new FakeMonitor(r, l));

        int rc = await session.RunAsync(CancellationToken.None);

        Assert.Equal(0, rc);
        AssertLogged(log, "could not reach spice2x");
    }

    [Fact]
    public async Task RunAsync_ProbeServerError_IsLoggedClearly()
    {
        using var reader = new ReaderScope(() => new List<string> { "ACR122U Reader 0" });
        var log = new List<string>();
        var inserter = new FakeInserter { ProbeException = NewSpiceApiException() };
        var session = CreateSession(new BridgeConfig(), log, inserter, (r, l) => new FakeMonitor(r, l));

        int rc = await session.RunAsync(CancellationToken.None);

        Assert.Equal(0, rc);
        AssertLogged(log, "responded, but reported");
    }

    [Fact]
    public async Task RunAsync_ProbeUnknownVersion_IsLoggedClearly()
    {
        using var reader = new ReaderScope(() => new List<string> { "ACR122U Reader 0" });
        var log = new List<string>();
        var inserter = new FakeInserter { ProbeResult = "" };
        var session = CreateSession(new BridgeConfig(), log, inserter, (r, l) => new FakeMonitor(r, l));

        int rc = await session.RunAsync(CancellationToken.None);

        Assert.Equal(0, rc);
        AssertLogged(log, "version unknown");
    }

    [Fact]
    public async Task RunAsync_ProbeUnexpectedError_IsLoggedClearly()
    {
        using var reader = new ReaderScope(() => new List<string> { "ACR122U Reader 0" });
        var log = new List<string>();
        var inserter = new FakeInserter { ProbeException = new InvalidOperationException("boom") };
        var session = CreateSession(new BridgeConfig(), log, inserter, (r, l) => new FakeMonitor(r, l));

        int rc = await session.RunAsync(CancellationToken.None);

        Assert.Equal(0, rc);
        AssertLogged(log, "unexpected error");
    }

    [Fact]
    public async Task RunAsync_WithPassword_RefreshesSession()
    {
        using var reader = new ReaderScope(() => new List<string> { "ACR122U Reader 0" });
        var log = new List<string>();
        var inserter = new FakeInserter();
        var cfg = new BridgeConfig { ApiPassword = "secret" };
        var session = CreateSession(cfg, log, inserter, (r, l) => new FakeMonitor(r, l));

        int rc = await session.RunAsync(CancellationToken.None);

        Assert.Equal(0, rc);
        Assert.True(inserter.Refreshed);
        AssertLogged(log, "session refreshed");
    }

    [Fact]
    public async Task RunAsync_WithPassword_RefreshFailure_IsLoggedClearly()
    {
        using var reader = new ReaderScope(() => new List<string> { "ACR122U Reader 0" });
        var log = new List<string>();
        var inserter = new FakeInserter { RefreshException = new SpiceConnectionException("down") };
        var cfg = new BridgeConfig { ApiPassword = "secret" };
        var session = CreateSession(cfg, log, inserter, (r, l) => new FakeMonitor(r, l));

        int rc = await session.RunAsync(CancellationToken.None);

        Assert.Equal(0, rc);
        Assert.False(inserter.Refreshed);
        AssertLogged(log, "could not reach spice2x");
    }

    [Fact]
    public async Task RunAsync_CancellationIsSwallowed()
    {
        using var reader = new ReaderScope(() => new List<string> { "ACR122U Reader 0" });
        var log = new List<string>();
        var inserter = new FakeInserter();
        var session = CreateSession(new BridgeConfig(), log, inserter, (r, l) => new CancellingMonitor(r, l));

        int rc = await session.RunAsync(CancellationToken.None);

        Assert.Equal(0, rc);
        AssertLogged(log, "[[bridge]] stopped.");
    }

    [Fact]
    public async Task SpiceClientInserter_InsertsThroughRealClient()
    {
        await using var server = new MinimalSpiceServer(_ => """{ "id": __ID__, "errors": [], "data": [true] }""");
        var client = new SpiceClient("127.0.0.1", server.Port);
        await using var inserter = new SpiceClientInserter(client);

        await inserter.InsertAsync(0, "E0040001ABCDEF12", CancellationToken.None);
    }

    [Fact]
    public async Task SpiceClientInserter_ProbesAndRefreshesThroughRealClient()
    {
        await using var server = new MinimalSpiceServer(call => call switch
        {
            "control.session_refresh" => """{ "id": __ID__, "errors": [], "data": [""] }""",
            "info.launcher" => """{ "id": __ID__, "errors": [], "data": [{ "version": "2.6.0" }] }""",
            _ => """{ "id": __ID__, "errors": [], "data": [] }""",
        });
        var client = new SpiceClient("127.0.0.1", server.Port);
        await using var inserter = new SpiceClientInserter(client);

        await inserter.RefreshSessionAsync(CancellationToken.None);
        Assert.Equal("2.6.0", await inserter.ProbeAsync(CancellationToken.None));
    }

    [Fact]
    public async Task DefaultClientFactory_ReturnsWorkingInserter()
    {
        await using var inserter = BridgeSession.DefaultClientFactory(new BridgeConfig());

        Assert.NotNull(inserter);
    }

    [Fact]
    public async Task HandleTap_UnknownUidUsesDefaultCode()
    {
        var log = new List<string>();
        var inserter = new FakeInserter();
        var session = CreateSession(new BridgeConfig { DefaultCode = "E0040001ABCDEF12" }, log, inserter);

        await session.HandleTapAsync(inserter, "9999999999999999", CancellationToken.None);

        var insert = Assert.Single(inserter.Inserts);
        Assert.Equal("E0040001ABCDEF12", insert.Code);
        AssertLogged(log, "using default");
    }

    [Fact]
    public async Task HandleTap_UnknownUidWithoutDefault_DoesNothing()
    {
        var log = new List<string>();
        var inserter = new FakeInserter();
        var session = CreateSession(new BridgeConfig(), log, inserter);

        await session.HandleTapAsync(inserter, "9999999999999999", CancellationToken.None);

        Assert.Empty(inserter.Inserts);
        AssertLogged(log, "no mapping and no default");
    }

    [Fact]
    public async Task HandleTap_NullUid_LogsAndDoesNothing()
    {
        var log = new List<string>();
        var inserter = new FakeInserter();
        var session = CreateSession(new BridgeConfig(), log, inserter);

        await session.HandleTapAsync(inserter, null, CancellationToken.None);

        Assert.Empty(inserter.Inserts);
        AssertLogged(log, "could not be read");
    }

    [Fact]
    public async Task HandleTap_MappedUid_InsertsCode()
    {
        var log = new List<string>();
        var inserter = new FakeInserter();
        var cfg = new BridgeConfig { Player = 1 };
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7", Code = "E0040001ABCDEF12", Name = "Mine" });
        var session = CreateSession(cfg, log, inserter);

        await session.HandleTapAsync(inserter, "04A2B3C4D5E6F7", CancellationToken.None);

        var insert = Assert.Single(inserter.Inserts);
        Assert.Equal(1, insert.Player);
        Assert.Equal("E0040001ABCDEF12", insert.Code);
        AssertLogged(log, "inserting E0040001ABCDEF12 → P2");
        AssertLogged(log, "[[api]] inserted");
    }

    [Fact]
    public async Task HandleTap_ApiError_IsLoggedNotThrown()
    {
        var log = new List<string>();
        var inserter = new FakeInserter { Exception = NewSpiceApiException() };
        var cfg = new BridgeConfig();
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7", Code = "E0040001ABCDEF12" });
        var session = CreateSession(cfg, log, inserter);

        await session.HandleTapAsync(inserter, "04A2B3C4D5E6F7", CancellationToken.None);

        AssertLogged(log, "server rejected insert");
    }

    [Fact]
    public async Task HandleTap_ConnectionError_IsLoggedNotThrown()
    {
        var log = new List<string>();
        var inserter = new FakeInserter { Exception = new SpiceConnectionException("down") };
        var cfg = new BridgeConfig();
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7", Code = "E0040001ABCDEF12" });
        var session = CreateSession(cfg, log, inserter);

        await session.HandleTapAsync(inserter, "04A2B3C4D5E6F7", CancellationToken.None);

        AssertLogged(log, "insert failed");
    }

    [Fact]
    public async Task HandleTap_GenericError_IsLoggedNotThrown()
    {
        var log = new List<string>();
        var inserter = new FakeInserter { Exception = new InvalidOperationException("boom") };
        var cfg = new BridgeConfig();
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7", Code = "E0040001ABCDEF12" });
        var session = CreateSession(cfg, log, inserter);

        await session.HandleTapAsync(inserter, "04A2B3C4D5E6F7", CancellationToken.None);

        AssertLogged(log, "insert failed");
    }
}
