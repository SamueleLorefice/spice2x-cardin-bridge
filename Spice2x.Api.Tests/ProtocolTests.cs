using System.Text;
using System.Text.Json;
using Spice2x.Api;
using Spice2x.Api.Models;
using Spice2x.Api.Protocol;

namespace Spice2x.Api.Tests;

public class ProtocolTests
{
    // ---------------------------------------------------------------- RC4

    [Fact]
    public void Rc4_EmptyKey_Throws()
    {
        Assert.Throws<ArgumentException>(() => new SpiceRc4(Array.Empty<byte>()));
        Assert.Throws<ArgumentException>(() => new SpiceRc4(""));
    }

    [Fact]
    public void Rc4_MatchesReferenceKeystream()
    {
        var a = new SpiceRc4("key");
        var b = new TestRc4(Encoding.UTF8.GetBytes("key"));

        byte[] data = Encoding.UTF8.GetBytes("hello world");
        byte[] copy = (byte[])data.Clone();

        a.Xor(data);
        b.Xor(copy);

        Assert.Equal(copy, data);
    }

    [Fact]
    public void Rc4_IsReversible()
    {
        byte[] original = Encoding.UTF8.GetBytes("payload");
        var enc = new SpiceRc4("key");
        byte[] cipher = (byte[])original.Clone();
        enc.Xor(cipher);

        var dec = new SpiceRc4("key");
        dec.Xor(cipher);

        Assert.Equal(original, cipher);
    }

    // ---------------------------------------------------------------- ModuleBase

    [Fact]
    public async Task Module_NoDataElement_Throws()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse()); // data = []
        var client = new SpiceClient("127.0.0.1", server.Port);

        var ex = await Assert.ThrowsAsync<SpiceConnectionException>(() => client.Info.GetAvsAsync());
        Assert.Contains("no data element", ex.Message);
    }

    [Fact]
    public async Task Module_NullDataElement_Throws()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse { Data = new object?[] { null } });
        var client = new SpiceClient("127.0.0.1", server.Port);

        var ex = await Assert.ThrowsAsync<SpiceConnectionException>(() => client.Info.GetAvsAsync());
        Assert.Contains("unparseable data element", ex.Message);
    }

    // ---------------------------------------------------------------- models

    [Fact]
    public void InputState_EqualityAndDeconstruct()
    {
        var a = new InputState("X", 0.5, true);
        var b = new InputState("X", 0.5, true);
        var c = new InputState("Y", 0.5, true);

        Assert.Equal(a, b);
        Assert.True(a == b);
        Assert.True(a != c);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.Equal(a.ToString(), b.ToString());
        Assert.Equal("X", a.Name);
        Assert.Equal(0.5, a.Value);
        Assert.True(a.Active);

        var (name, value, active) = a;
        Assert.Equal("X", name);
        Assert.Equal(0.5, value);
        Assert.True(active);
    }

    [Fact]
    public void TouchPoint_EqualityAndDeconstruct()
    {
        var a = new TouchPoint(1, 2, 3);
        var b = new TouchPoint(1, 2, 3);
        var c = new TouchPoint(9, 9, 9);

        Assert.Equal(a, b);
        Assert.True(a == b);
        Assert.True(a != c);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.Equal("1", a.Id.ToString());
        Assert.Equal(2, a.X);
        Assert.Equal(3, a.Y);

        var (id, x, y) = a;
        Assert.Equal(1, id);
        Assert.Equal(2, x);
        Assert.Equal(3, y);
    }

    [Fact]
    public void InfoModels_HaveDefaults()
    {
        var avs = new AvsInfo();
        Assert.Equal("", avs.Model);
        Assert.Equal("", avs.Destination);
        Assert.Equal("", avs.Specification);
        Assert.Equal("", avs.Revision);
        Assert.Equal("", avs.Extension);

        var launcher = new LauncherInfo();
        Assert.Equal("", launcher.Version);
        Assert.Equal("", launcher.CompileDate);
        Assert.Equal("", launcher.CompileTime);
        Assert.Equal("", launcher.SystemTime);
        Assert.Empty(launcher.Args);

        var mem = new MemoryInfo();
        Assert.Equal(0UL, mem.TotalVirtual);
        Assert.Equal(0UL, mem.UsedVirtual);
        Assert.Equal(0UL, mem.BytesVirtual);
        Assert.Equal(0UL, mem.TotalPhysical);
        Assert.Equal(0UL, mem.UsedPhysical);
        Assert.Equal(0UL, mem.BytesPhysical);
    }

    // ---------------------------------------------------------------- exceptions / response

    [Fact]
    public void SpiceApiException_ExposesFields()
    {
        var ex = new SpiceApiException("card", "insert", 42, new[] { "a", "b" });

        Assert.Equal("card", ex.Module);
        Assert.Equal("insert", ex.Function);
        Assert.Equal(42, ex.RequestId);
        Assert.Equal(new[] { "a", "b" }, ex.Errors);
        Assert.Contains("card.insert", ex.Message);
        Assert.Contains("a", ex.Message);
    }

    [Fact]
    public void SpiceConnectionException_Constructors()
    {
        var inner = new InvalidOperationException("inner");
        var wrapped = new SpiceConnectionException("wrapped", inner);
        Assert.Equal("wrapped", wrapped.Message);
        Assert.Same(inner, wrapped.InnerException);

        Assert.Equal("plain", new SpiceConnectionException("plain").Message);
    }

    [Fact]
    public void SpiceResponse_PropertyAccess()
    {
        var response = new SpiceResponse
        {
            Id = 7,
            Errors = new[] { "e" },
            Data = Array.Empty<JsonElement>(),
        };

        Assert.Equal(7, response.Id);
        Assert.Equal(new[] { "e" }, response.Errors);
        Assert.Empty(response.Data);
    }
}