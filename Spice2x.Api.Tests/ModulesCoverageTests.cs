using Spice2x.Api;

namespace Spice2x.Api.Tests;

/// <summary>Covers the remaining modules: analogs, buttons, lights, touch, keypads, memory, resize, iidx.</summary>
public class ModulesCoverageTests
{
    private static SpiceClient Client(FakeSpiceServer server, string? password = null) =>
        new("127.0.0.1", server.Port, password);

    // ---------------------------------------------------------------- analogs

    [Fact]
    public async Task Analogs_Read_ParsesStates()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse
        {
            Data = new object?[]
            {
                new { name = "LX", state = 0.5, active = true },
                new { name = "LY", state = 1.0, active = false },
                new { active = true },            // missing name/state -> defaults
                new { name = 123, state = 0.5 },  // non-string name + missing active
                "not-an-object",                  // skipped
                42,                               // skipped
            },
        });
        var result = await Client(server).Analogs.ReadAsync();

        Assert.Equal(4, result.Count);
        Assert.Equal(new("LX", 0.5, true), result[0]);
        Assert.Equal(new("LY", 1.0, false), result[1]);
        Assert.Equal(new("", 0.0, true), result[2]);
        Assert.Equal(new("", 0.5, false), result[3]);
    }

    [Fact]
    public async Task Analogs_Write_SendsNestedStates()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        await Client(server).Analogs.WriteAsync([("LX", 0.5), ("LY", 1.0)]);

        var req = server.LastRequest;
        Assert.Equal("analogs", req.Module);
        Assert.Equal("write", req.Function);
        var first = Assert.IsType<object?[]>(req.Params[0]);
        Assert.Equal("LX", first[0]);
        Assert.Equal(0.5, Convert.ToDouble(first[1]));
    }

    [Fact]
    public async Task Analogs_WriteReset_AllVsNamed()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        var client = Client(server);

        await client.Analogs.WriteResetAsync();
        Assert.Empty(server.LastRequest.Params);

        await client.Analogs.WriteResetAsync(["LX"]);
        Assert.Equal("LX", server.LastRequest.Params[0]);
    }

    // ---------------------------------------------------------------- buttons

    [Fact]
    public async Task Buttons_Read_ParsesStates()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse
        {
            Data = new object?[]
            {
                new { name = "P1Btn1", state = 1, active = true },
                new { name = "P1Btn2", state = 0, active = false },
            },
        });
        var result = await Client(server).Buttons.ReadAsync();

        Assert.Equal(2, result.Count);
        Assert.Equal(new("P1Btn1", 1.0, true), result[0]);
        Assert.Equal(new("P1Btn2", 0.0, false), result[1]);
    }

    [Fact]
    public async Task Buttons_Write_SendsBoolStates()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        await Client(server).Buttons.WriteAsync([("P1Btn1", true)]);

        var req = server.LastRequest;
        Assert.Equal("buttons", req.Module);
        var first = Assert.IsType<object?[]>(req.Params[0]);
        Assert.Equal("P1Btn1", first[0]);
        Assert.Equal(true, first[1]);
    }

    [Fact]
    public async Task Buttons_WriteReset_AllVsNamed()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        var client = Client(server);

        await client.Buttons.WriteResetAsync();
        Assert.Empty(server.LastRequest.Params);

        await client.Buttons.WriteResetAsync(["P1Btn1"]);
        Assert.Equal("P1Btn1", server.LastRequest.Params[0]);
    }

    // ---------------------------------------------------------------- lights

    [Fact]
    public async Task Lights_Read_AllVsNamed()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse
        {
            Data = new object?[] { new { name = "L1", state = 0.5, active = true } },
        });
        var client = Client(server);

        var all = await client.Lights.ReadAsync();
        Assert.Equal("lights", server.LastRequest.Module);
        Assert.Equal("read", server.LastRequest.Function);
        Assert.Empty(server.LastRequest.Params);
        Assert.Single(all);

        await client.Lights.ReadAsync(["L1"]);
        Assert.Equal("L1", server.LastRequest.Params[0]);
    }

    [Fact]
    public async Task Lights_Write_And_Reset()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        var client = Client(server);

        await client.Lights.WriteAsync([("L1", 0.25)]);
        Assert.Equal("write", server.LastRequest.Function);

        await client.Lights.WriteResetAsync();
        Assert.Empty(server.LastRequest.Params);

        await client.Lights.WriteResetAsync(["L1"]);
        Assert.Equal("L1", server.LastRequest.Params[0]);
    }

    // ---------------------------------------------------------------- touch

    [Fact]
    public async Task Touch_Read_ParsesPoints()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse
        {
            Data = new object?[] { new object?[] { 1L, 10L, 20L }, new object?[] { 2L, 30L, 40L }, new object?[] { 3L }, "x" },
        });
        var result = await Client(server).Touch.ReadAsync();

        Assert.Equal(2, result.Count);
        Assert.Equal(new(1, 10, 20), result[0]);
        Assert.Equal(new(2, 30, 40), result[1]);
    }

    [Fact]
    public async Task Touch_Write_And_Reset()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        var client = Client(server);

        await client.Touch.WriteAsync([(1, 10, 20), (2, 30, 40)]);
        Assert.Equal("touch", server.LastRequest.Module);
        Assert.Equal("write", server.LastRequest.Function);
        var p0 = Assert.IsType<object?[]>(server.LastRequest.Params[0]);
        Assert.Equal(1, Convert.ToInt32(p0[0]));
        Assert.Equal(10, Convert.ToInt32(p0[1]));
        Assert.Equal(20, Convert.ToInt32(p0[2]));

        await client.Touch.WriteResetAsync([3, 4]);
        Assert.Equal("write_reset", server.LastRequest.Function);
        Assert.Equal(2, server.LastRequest.Params.Length);
        Assert.Equal(3, Convert.ToInt32(server.LastRequest.Params[0]));
    }

    // ---------------------------------------------------------------- keypads

    [Fact]
    public async Task Keypads_Write_Set_Get()
    {
        await using var server = new FakeSpiceServer(req => req.Function == "get"
            ? new WireResponse { Data = new object?[] { "1", "2" } }
            : new WireResponse());
        var client = Client(server);

        await client.Keypads.WriteAsync(1, "123");
        Assert.Equal("keypads", server.LastRequest.Module);
        Assert.Equal("write", server.LastRequest.Function);
        Assert.Equal(1, Convert.ToInt32(server.LastRequest.Params[0]));
        Assert.Equal("123", server.LastRequest.Params[1]);

        await client.Keypads.SetAsync(1, "AB");
        Assert.Equal("set", server.LastRequest.Function);
        Assert.Equal(new object?[] { 1L, "A", "B" }, server.LastRequest.Params);

        var pressed = await client.Keypads.GetAsync(1);
        Assert.Equal("get", server.LastRequest.Function);
        Assert.Equal(2, pressed.Count);
        Assert.Equal("1", pressed[0].GetString());
    }

    // ---------------------------------------------------------------- memory

    [Fact]
    public async Task Memory_Write_Read_Signature()
    {
        await using var server = new FakeSpiceServer(req => req.Function switch
        {
            "read" => new WireResponse { Data = new object?[] { "AABBCC" } },
            "signature" => new WireResponse { Data = new object?[] { 12345L } },
            _ => new WireResponse(),
        });
        var client = Client(server);

        await client.Memory.WriteAsync("bm2dx.dll", "DEADBEEF", 0x100);
        Assert.Equal("memory", server.LastRequest.Module);
        Assert.Equal("write", server.LastRequest.Function);
        Assert.Equal("bm2dx.dll", server.LastRequest.Params[0]);
        Assert.Equal("DEADBEEF", server.LastRequest.Params[1]);
        Assert.Equal(0x100, Convert.ToInt32(server.LastRequest.Params[2]));

        var read = await client.Memory.ReadAsync("bm2dx.dll", 0x100, 3);
        Assert.Equal("read", server.LastRequest.Function);
        Assert.Equal("AABBCC", read);

        var sig = await client.Memory.PatchSignatureAsync("bm2dx.dll", "75??90", "", 0, 1);
        Assert.Equal("signature", server.LastRequest.Function);
        Assert.Equal(5, server.LastRequest.Params.Length);
        Assert.Equal("12345", sig);
    }

    [Fact]
    public async Task Memory_Read_NonString_Throws()
    {
        await using var server = new FakeSpiceServer(_ =>
            new WireResponse { Data = new object?[] { true } });
        var client = Client(server);
        await Assert.ThrowsAsync<SpiceConnectionException>(
            () => client.Memory.ReadAsync("bm2dx.dll", 0, 1));
    }

    [Fact]
    public async Task Memory_PatchSignature_NonNumber_Throws()
    {
        await using var server = new FakeSpiceServer(_ =>
            new WireResponse { Data = new object?[] { "abc" } });
        var client = Client(server);
        await Assert.ThrowsAsync<SpiceConnectionException>(
            () => client.Memory.PatchSignatureAsync("bm2dx.dll", "75??90", "", 0, 1));
    }

    // ---------------------------------------------------------------- resize

    [Fact]
    public async Task Resize_Enable_And_Scene()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        var client = Client(server);

        await client.Resize.SetEnabledAsync(true);
        Assert.Equal("resize", server.LastRequest.Module);
        Assert.Equal("image_resize_enable", server.LastRequest.Function);
        Assert.Equal(true, server.LastRequest.Params[0]);

        await client.Resize.SetSceneAsync(2);
        Assert.Equal("image_resize_set_scene", server.LastRequest.Function);
        Assert.Equal(2, Convert.ToInt32(server.LastRequest.Params[0]));
    }

    // ---------------------------------------------------------------- iidx

    [Fact]
    public async Task Iidx_Ticker_And_Tapeleds()
    {
        await using var server = new FakeSpiceServer(req => req.Function == "ticker_get" || req.Function == "tapeled_get"
            ? new WireResponse { Data = new object?[] { "x" } }
            : new WireResponse());
        var client = Client(server);

        var ticker = await client.Iidx.GetTickerAsync();
        Assert.Equal("iidx", server.LastRequest.Module);
        Assert.Equal("ticker_get", server.LastRequest.Function);
        Assert.Single(ticker);

        await client.Iidx.TickerSetAsync("TEXT");
        Assert.Equal("ticker_set", server.LastRequest.Function);
        Assert.Equal("TEXT", server.LastRequest.Params[0]);

        await client.Iidx.TickerResetAsync();
        Assert.Equal("ticker_reset", server.LastRequest.Function);
        Assert.Empty(server.LastRequest.Params);

        var all = await client.Iidx.GetTapeledAsync();
        Assert.Equal("tapeled_get", server.LastRequest.Function);
        Assert.Empty(server.LastRequest.Params);
        Assert.Single(all);

        await client.Iidx.GetTapeledAsync(["Stage Left"]);
        Assert.Equal("Stage Left", server.LastRequest.Params[0]);
    }
}