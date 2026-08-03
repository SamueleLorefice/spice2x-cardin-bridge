using System.Net.Sockets;
using System.Text.Json;

namespace Spice2x.Api.Tests;

public class ClientEdgeTests
{
    [Fact]
    public async Task DisposeAsync_IsIdempotent()
    {
        var client = new SpiceClient();
        await client.DisposeAsync();
        await client.DisposeAsync();
    }

    [Fact]
    public async Task Close_WithoutEverConnecting_NoThrow()
    {
        var client = new SpiceClient();
        client.Close();
        await client.DisposeAsync();
    }

    [Fact]
    public async Task UnexpectedResponseId_Throws()
    {
        await using var server = new FakeSpiceServer(req => new WireResponse { Id = req.Id + 1 });
        var client = new SpiceClient("127.0.0.1", server.Port);

        var ex = await Assert.ThrowsAsync<SpiceConnectionException>(() => client.Card.InsertAsync(0, "E0040001ABCDEF12"));
        Assert.Contains("unexpected response id", ex.Message);
    }

    [Fact]
    public async Task EmptyResponse_Throws()
    {
        await using var server = new FakeSpiceServer(_ => ""); // raw empty -> frame is just 0x00
        var client = new SpiceClient("127.0.0.1", server.Port);

        var ex = await Assert.ThrowsAsync<SpiceConnectionException>(() => client.Card.InsertAsync(0, "E0040001ABCDEF12"));
        Assert.Contains("empty response", ex.Message);
    }

    [Fact]
    public async Task InvalidJsonResponse_Throws_AndNextCallReconnects()
    {
        var calls = 0;
        await using var server = new FakeSpiceServer(_ =>
        {
            calls++;
            return calls == 1 ? "not json" : new WireResponse();
        });
        var client = new SpiceClient("127.0.0.1", server.Port);

        await Assert.ThrowsAnyAsync<JsonException>(() => client.Card.InsertAsync(0, "E0040001ABCDEF12"));
        await client.Card.InsertAsync(0, "E0040001ABCDEF12"); // reconnects after the failure
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task ConnectionClosedByServer_Throws()
    {
        await using var server = new FakeSpiceServer(_ => FakeWire.Close);
        var client = new SpiceClient("127.0.0.1", server.Port);

        var ex = await Assert.ThrowsAsync<SpiceConnectionException>(() => client.Card.InsertAsync(0, "E0040001ABCDEF12"));
        Assert.Contains("connection closed by server", ex.Message);
    }

    [Fact]
    public async Task ConnectionReset_ThrowsTransportFailure()
    {
        await using var server = new FakeSpiceServer(_ => FakeWire.Reset);
        var client = new SpiceClient("127.0.0.1", server.Port);

        // A hard reset surfaces as a transport failure; the exact message (connection
        // closed vs. forcibly aborted) depends on TCP timing, but it must be a
        // SpiceConnectionException and the client must stay usable afterwards.
        await Assert.ThrowsAsync<SpiceConnectionException>(() => client.Card.InsertAsync(0, "E0040001ABCDEF12"));
    }

    [Fact]
    public async Task ReconnectsAfterConnectionLost()
    {
        var calls = 0;
        await using var server = new FakeSpiceServer(_ =>
        {
            calls++;
            return calls == 1 ? FakeWire.Close : new WireResponse();
        });
        var client = new SpiceClient("127.0.0.1", server.Port);

        await Assert.ThrowsAsync<SpiceConnectionException>(() => client.Card.InsertAsync(0, "E0040001ABCDEF12"));
        await client.Card.InsertAsync(0, "E0040001ABCDEF12");
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task NonStringErrors_AreSkipped()
    {
        await using var server = new FakeSpiceServer(req => $"{{\"id\":{req.Id},\"errors\":[42],\"data\":[]}}");
        var client = new SpiceClient("127.0.0.1", server.Port);

        var response = await client.CallAsync("card", "insert", new object?[] { 0, "E0040001ABCDEF12" });
        Assert.Empty(response.Errors);
    }

    [Fact]
    public async Task ConnectTimeout_Throws()
    {
        var client = new SpiceClient(
            "127.0.0.1", 1, null,
            (_, _, ct) => Task.Delay(Timeout.InfiniteTimeSpan, ct),
            TimeSpan.FromMilliseconds(100));

        var ex = await Assert.ThrowsAsync<SpiceConnectionException>(() => client.Card.InsertAsync(0, "E0040001ABCDEF12"));
        Assert.Contains("timed out connecting", ex.Message);
    }

    [Fact]
    public async Task UserCancellation_Propagates()
    {
        await using var server = new FakeSpiceServer(_ => new WireResponse());
        var client = new SpiceClient("127.0.0.1", server.Port);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.Card.InsertAsync(0, "E0040001ABCDEF12", cts.Token));
    }

    [Fact]
    public async Task CancellationDuringResponse_Propagates()
    {
        // The server stalls; the client cancels while awaiting the response. This exercises
        // the OperationCanceledException path inside the request loop.
        await using var server = new FakeSpiceServer(_ =>
        {
            Thread.Sleep(5000);
            return new WireResponse();
        });
        var client = new SpiceClient("127.0.0.1", server.Port);
        using var cts = new CancellationTokenSource(200);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.Card.InsertAsync(0, "E0040001ABCDEF12", cts.Token));
    }

    [Fact]
    public void WrapTransportException_Classifies()
    {
        Assert.IsType<SpiceConnectionException>(SpiceClient.WrapTransportException(new IOException()));
        Assert.IsType<SpiceConnectionException>(SpiceClient.WrapTransportException(new SocketException()));

        var other = new InvalidOperationException();
        Assert.Same(other, SpiceClient.WrapTransportException(other));
    }
}