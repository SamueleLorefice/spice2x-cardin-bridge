using CardInBridge.SmartReader;

namespace CardInBridge.Tests;

public class CardMonitorTests
{
    private static CardMonitor Monitor(Queue<(string? Uid, string? Error)> reads)
    {
        var monitor = new CardMonitor("reader", _ => { });
        (string?, string?) last = (null, "no card on the reader");
        monitor.ReadUidDetailedSource = _ =>
        {
            if (reads.Count > 0)
                last = reads.Dequeue();
            return last;
        };
        return monitor;
    }

    [Fact]
    public async Task RunAsync_FiresCardOncePerPresentEdgeAndRemovedOnEdge()
    {
        var reads = new Queue<(string?, string?)>();
        reads.Enqueue(("UID1", null));             // present edge -> onCard
        reads.Enqueue(("UID1", null));             // still present -> no re-fire
        reads.Enqueue((null, "no card on the reader")); // removed edge -> onRemoved
        reads.Enqueue(("UID2", null));             // present edge again -> onCard
        var monitor = Monitor(reads);

        var cards = new List<string>();
        int removals = 0;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var task = monitor.RunAsync(
            onCard: (uid, _) => { cards.Add(uid!); return Task.CompletedTask; },
            onRemoved: () => removals++,
            cts.Token);

        await WaitUntilAsync(() => cards.Count == 2 && removals == 1, TimeSpan.FromSeconds(5));
        await task;

        Assert.Equal(["UID1", "UID2"], cards);
        Assert.Equal(1, removals);
    }

    [Fact]
    public async Task RunAsync_DoesNotFireRemovedForRepeatedAbsence()
    {
        var reads = new Queue<(string?, string?)>();
        reads.Enqueue((null, "no card on the reader"));
        reads.Enqueue((null, "no card on the reader"));
        reads.Enqueue((null, "no card on the reader"));
        var monitor = Monitor(reads);

        int removals = 0;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var task = monitor.RunAsync(
            onCard: (_, _) => Task.CompletedTask,
            onRemoved: () => removals++,
            cts.Token);

        await WaitUntilAsync(() => reads.Count == 0, TimeSpan.FromSeconds(5));
        await task;

        Assert.Equal(0, removals);
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("condition not met within timeout");
            await Task.Delay(50);
        }
    }
}
