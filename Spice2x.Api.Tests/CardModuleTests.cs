using Spice2x.Api;

namespace Spice2x.Api.Tests;

public class CardModuleTests
{
    [Fact]
    public async Task InsertAsync_SendsCardInsert()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        var client = new SpiceClient("127.0.0.1", server.Port);

        await client.Card.InsertAsync(0, "e0040001abcdef12");

        var req = server.LastRequest;
        Assert.Equal("card", req.Module);
        Assert.Equal("insert", req.Function);
        Assert.Equal(0, Convert.ToInt32(req.Params[0]));
        Assert.Equal("E0040001ABCDEF12", req.Params[1]);
    }

    [Fact]
    public async Task InsertAsync_UppercasesCardId()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        var client = new SpiceClient("127.0.0.1", server.Port);

        await client.Card.InsertAsync(1, "e0040001abcdef12");

        Assert.Equal("E0040001ABCDEF12", server.LastRequest.Params[1]);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(-1)]
    public async Task InsertAsync_RejectsInvalidIndex(int index)
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        var client = new SpiceClient("127.0.0.1", server.Port);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.Card.InsertAsync(index, "E0040001ABCDEF12"));
    }

    [Fact]
    public async Task InsertAsync_RejectsInvalidCardId()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        var client = new SpiceClient("127.0.0.1", server.Port);

        await Assert.ThrowsAsync<ArgumentException>(() => client.Card.InsertAsync(0, "ZZZZ"));
    }
}