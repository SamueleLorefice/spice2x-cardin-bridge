using CardInBridge.Ui;

namespace CardInBridge.Tests;

public class LiveLogTests
{
    [Fact]
    public void Add_And_Snapshot_PreserveOrder()
    {
        var log = new LiveLog(10);
        log.Add("a");
        log.Add("b");

        Assert.Equal(new[] { "a", "b" }, log.Snapshot());
    }

    [Fact]
    public void Add_EvictsOldestBeyondCapacity()
    {
        var log = new LiveLog(2);
        log.Add("a");
        log.Add("b");
        log.Add("c");

        Assert.Equal(new[] { "b", "c" }, log.Snapshot());
    }

    [Fact]
    public void Snapshot_ReturnsCopyNotLiveView()
    {
        var log = new LiveLog(5);
        log.Add("a");
        var snapshot = log.Snapshot();
        log.Add("b");

        Assert.Equal(new[] { "a" }, snapshot);
    }
}
