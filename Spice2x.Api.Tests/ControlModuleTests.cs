using Spice2x.Api;

namespace Spice2x.Api.Tests;

public class ControlModuleTests
{
    private static SpiceClient Client(FakeSpiceServer server, string? password = null) =>
        new("127.0.0.1", server.Port, password);

    [Theory]
    [InlineData(SpiceSignal.SigAbort, "SIGABRT")]
    [InlineData(SpiceSignal.SigFpe, "SIGFPE")]
    [InlineData(SpiceSignal.SigIll, "SIGILL")]
    [InlineData(SpiceSignal.SigInt, "SIGINT")]
    [InlineData(SpiceSignal.SigSegv, "SIGSEGV")]
    [InlineData(SpiceSignal.SigTerm, "SIGTERM")]
    public async Task Raise_MapsSignalToString(SpiceSignal signal, string expected)
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        await Client(server).Control.RaiseAsync(signal);

        Assert.Equal("control", server.LastRequest.Module);
        Assert.Equal("raise", server.LastRequest.Function);
        Assert.Equal(expected, server.LastRequest.Params[0]);
    }

    [Fact]
    public async Task Raise_UnknownSignal_Throws()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            Client(server).Control.RaiseAsync((SpiceSignal)999));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public async Task Exit_WithOptionalCode(int? code)
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        await Client(server).Control.ExitAsync(code);

        Assert.Equal("control", server.LastRequest.Module);
        Assert.Equal("exit", server.LastRequest.Function);
        if (code is null)
            Assert.Empty(server.LastRequest.Params);
        else
            Assert.Equal(code.Value, Convert.ToInt32(server.LastRequest.Params[0]));
    }

    [Fact]
    public async Task Exit_WhenServerCloses_Swallowed()
    {
        await using var server = new FakeSpiceServer(_ => FakeWire.Close);
        await Client(server).Control.ExitAsync(); // must not throw
    }

    [Fact]
    public async Task Restart_Shutdown_Reboot_SwallowConnectionLoss()
    {
        await using var server = new FakeSpiceServer(_ => FakeWire.Close);
        var control = Client(server).Control;

        await control.RestartAsync();
        Assert.Equal("restart", server.LastRequest.Function);

        await control.ShutdownAsync();
        Assert.Equal("shutdown", server.LastRequest.Function);

        await control.RebootAsync();
        Assert.Equal("reboot", server.LastRequest.Function);
    }

    [Fact]
    public async Task Restart_NormalReply_NoThrow()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        await Client(server).Control.RestartAsync();
        Assert.Equal("restart", server.LastRequest.Function);
    }

    [Fact]
    public async Task RefreshSession_ReturnsNewPassword_AndRebuildsCipher()
    {
        const string password = "hunter2";
        await using var server = new FakeSpiceServer(
            req => req.Function == "session_refresh"
                ? new WireResponse { Data = new object?[] { "NEWPASS" } }
                : new WireResponse(),
            password);
        var client = Client(server, password);

        string session = await client.Control.RefreshSessionAsync();
        Assert.Equal("NEWPASS", session);

        // a follow-up call must still work on the re-keyed connection
        await client.Card.InsertAsync(0, "E0040001ABCDEF12");
        Assert.Equal("card", server.LastRequest.Module);
    }

    [Fact]
    public async Task RefreshSession_NonStringOrMissingData_ReturnsEmpty()
    {
        await using var server = new FakeSpiceServer(
            req => new WireResponse { Data = new object?[] { 42L } });
        var client = Client(server);

        Assert.Equal("", await client.Control.RefreshSessionAsync());

        await using var server2 = new FakeSpiceServer(_ => new WireResponse());
        var client2 = Client(server2);
        Assert.Equal("", await client2.Control.RefreshSessionAsync());
    }
}