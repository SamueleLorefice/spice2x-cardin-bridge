using CardInBridge.SmartReader;

namespace CardInBridge.Tests;

public class ReaderPickerTests
{
    [Fact]
    public void Pick_ReturnsNullWhenNoReaders()
    {
        using var scope = new ReaderScope(() => new List<string>());

        Assert.Null(ReaderPicker.Pick("anything"));
    }

    [Fact]
    public void Pick_ReturnsConfiguredReaderIgnoringCase()
    {
        using var scope = new ReaderScope(() => new List<string> { "Acr122u Pn532", "Other" });

        Assert.Equal("Acr122u Pn532", ReaderPicker.Pick("acr122u pn532"));
    }

    [Fact]
    public void Pick_FallsBackToFirstAcr122()
    {
        using var scope = new ReaderScope(() => new List<string> { "Other Reader", "ACR122U SmartCard Reader 0", "ACR122U SmartCard Reader 1" });

        Assert.Equal("ACR122U SmartCard Reader 0", ReaderPicker.Pick(""));
    }

    [Fact]
    public void Pick_ReturnsSingleReaderWhenConfiguredDoesNotMatch()
    {
        using var scope = new ReaderScope(() => new List<string> { "Only Reader" });

        Assert.Equal("Only Reader", ReaderPicker.Pick("configured-but-missing"));
    }

    [Fact]
    public void Pick_ReturnsNullWhenConfiguredDoesNotMatchAndMultipleReaders()
    {
        using var scope = new ReaderScope(() => new List<string> { "One", "Two" });

        Assert.Null(ReaderPicker.Pick("configured-but-missing"));
    }

    [Fact]
    public void WaitForCard_ReturnsUidWhenFound()
    {
        using var scope = new ReaderScope(() => new List<string>(), _ => "04A2B3C4D5E6F7");

        Assert.Equal("04A2B3C4D5E6F7", ReaderPicker.WaitForCard("reader", 5));
    }

    [Fact]
    public void WaitForCard_ReturnsNullImmediatelyWhenTimeoutIsZero()
    {
        using var scope = new ReaderScope(() => new List<string>(), _ => null);

        Assert.Null(ReaderPicker.WaitForCard("reader", 0));
    }

    [Fact]
    public void WaitForCard_InvokesHeartbeatWhileWaiting()
    {
        int heartbeats = 0;
        using var scope = new ReaderScope(() => new List<string>(), _ => null);

        ReaderPicker.WaitForCard("reader", 1, () => heartbeats++);

        Assert.True(heartbeats > 0);
    }
}
