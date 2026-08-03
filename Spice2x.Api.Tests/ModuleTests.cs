using Spice2x.Api;

namespace Spice2x.Api.Tests;

public class ModuleTests
{
    [Fact]
    public async Task Coin_Get_ReturnsQueueAmount()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse { Data = new object?[] { 7L } });
        var client = new SpiceClient("127.0.0.1", server.Port);

        Assert.Equal(7UL, await client.Coin.GetAsync());
        var req = server.LastRequest;
        Assert.Equal("coin", req.Module);
        Assert.Equal("get", req.Function);
    }

    [Fact]
    public async Task Coin_Insert_OmitsParamForOne()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        var client = new SpiceClient("127.0.0.1", server.Port);

        await client.Coin.InsertAsync();
        Assert.Empty(server.LastRequest.Params);

        await client.Coin.InsertAsync(5);
        Assert.Equal(5, Convert.ToInt32(server.LastRequest.Params[0]));
    }

    [Fact]
    public async Task Coin_Set_SendsAmount()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        var client = new SpiceClient("127.0.0.1", server.Port);

        await client.Coin.SetAsync(9);

        Assert.Equal("coin", server.LastRequest.Module);
        Assert.Equal("set", server.LastRequest.Function);
        Assert.Equal(9, Convert.ToInt32(server.LastRequest.Params[0]));
    }

    [Fact]
    public async Task Coin_Blocker_Get_And_Set()
    {
        await using var server = new FakeSpiceServer(req => req.Function == "blocker_get"
            ? new WireResponse { Data = new object?[] { true } }
            : new WireResponse());
        var client = new SpiceClient("127.0.0.1", server.Port);

        Assert.True(await client.Coin.BlockerGetAsync());
        Assert.Equal("coin", server.LastRequest.Module);
        Assert.Equal("blocker_get", server.LastRequest.Function);

        await client.Coin.BlockerSetAsync(false);
        Assert.Equal("blocker_set", server.LastRequest.Function);
        Assert.Equal(false, server.LastRequest.Params[0]);
    }

    [Fact]
    public async Task Coin_BlockerGet_False()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse { Data = new object?[] { false } });
        var client = new SpiceClient("127.0.0.1", server.Port);
        Assert.False(await client.Coin.BlockerGetAsync());
    }

    [Fact]
    public async Task Info_Launcher_ParsesTypedModel()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse
        {
            Data = new object?[]
            {
                new { version = "1.0-V-1", compile_date = "Jan 1 2026", compile_time = "00:00:00",
                      system_time = "2026-08-03T00:00:00Z", args = new[] { "spicecfg.exe" } },
            },
        });
        var client = new SpiceClient("127.0.0.1", server.Port);

        var info = await client.Info.GetLauncherAsync();

        Assert.Equal("1.0-V-1", info.Version);
        Assert.Equal("Jan 1 2026", info.CompileDate);
        Assert.Equal("00:00:00", info.CompileTime);
        Assert.Equal("2026-08-03T00:00:00Z", info.SystemTime);
        Assert.Equal(new[] { "spicecfg.exe" }, info.Args);
    }

    [Fact]
    public async Task Info_Avs_ParsesTypedModel()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse
        {
            Data = new object?[] { new { model = "LDJ", dest = "J", spec = "B", rev = "A", ext = "2017082800" } },
        });
        var client = new SpiceClient("127.0.0.1", server.Port);

        var avs = await client.Info.GetAvsAsync();

        Assert.Equal("LDJ", avs.Model);
        Assert.Equal("J", avs.Destination);
        Assert.Equal("B", avs.Specification);
        Assert.Equal("A", avs.Revision);
        Assert.Equal("2017082800", avs.Extension);
    }

    [Fact]
    public async Task Info_Memory_ParsesTypedModel()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse
        {
            Data = new object?[]
            {
                new { totalVirtual = 1UL, usedVirtual = 2UL, bytesVirtual = 3UL,
                      totalPhysical = 4UL, usedPhysical = 5UL, bytesPhysical = 6UL },
            },
        });
        var client = new SpiceClient("127.0.0.1", server.Port);

        var mem = await client.Info.GetMemoryAsync();

        Assert.Equal(1UL, mem.TotalVirtual);
        Assert.Equal(2UL, mem.UsedVirtual);
        Assert.Equal(3UL, mem.BytesVirtual);
        Assert.Equal(4UL, mem.TotalPhysical);
        Assert.Equal(5UL, mem.UsedPhysical);
        Assert.Equal(6UL, mem.BytesPhysical);
    }

    [Fact]
    public async Task ServerErrors_ThrowSpiceApiException()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse { Errors = { "card failed" } });
        var client = new SpiceClient("127.0.0.1", server.Port);

        var ex = await Assert.ThrowsAsync<SpiceApiException>(() => client.Card.InsertAsync(0, "E0040001ABCDEF12"));
        Assert.Equal("card failed", Assert.Single(ex.Errors));
        Assert.Contains("card.insert", ex.Message);
    }

    [Fact]
    public async Task ConnectionRefused_ThrowsSpiceConnectionException()
    {
        // Grab a free port by binding and releasing a listener.
        using var temp = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        temp.Start();
        int port = ((System.Net.IPEndPoint)temp.LocalEndpoint).Port;
        temp.Stop();

        var client = new SpiceClient("127.0.0.1", port);
        await Assert.ThrowsAsync<SpiceConnectionException>(() => client.Card.InsertAsync(0, "E0040001ABCDEF12"));
    }

    [Fact]
    public async Task Rc4Password_RoundTripsThroughStreamingCipher()
    {
        const string password = "hunter2";
        await using var server = new FakeSpiceServer(
            req => req.Module == "info"
                ? new WireResponse { Data = new object?[] { new { version = "1.0-V-1" } } }
                : new WireResponse(),
            password);
        var client = new SpiceClient("127.0.0.1", server.Port, password);

        await client.Card.InsertAsync(0, "E0040001ABCDEF12");
        var info = await client.Info.GetLauncherAsync(); // second call exercises continuing keystream
        Assert.Equal("1.0-V-1", info.Version);

        var cardReq = server.Requests[0];
        Assert.Equal("card", cardReq.Module);
        Assert.Equal("insert", cardReq.Function);
        Assert.Equal(0, Convert.ToInt32(cardReq.Params[0]));
        Assert.Equal("E0040001ABCDEF12", cardReq.Params[1]);

        Assert.Equal(2, server.Requests.Count);
        Assert.Equal("info", server.Requests[1].Module);
    }
}