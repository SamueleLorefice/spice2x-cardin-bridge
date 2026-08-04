using CardInBridge.Config;

namespace CardInBridge.Tests;

public class MenuCommandTests
{
    [Fact]
    public async Task Menu_QuitImmediately_ReturnsZero()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        Input.PushChoice(console, 6);

        int rc = await AppRunner.Run("--config", dir.ConfigPath);

        Assert.Equal(0, rc);
    }

    [Fact]
    public async Task Menu_ListReadersWithNoReaders_ShowsMessage()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        using var reader = new ReaderScope(() => new List<string>());
        Input.PushChoice(console, 5);
        Input.PushChoice(console, 6);

        int rc = await AppRunner.Run("--config", dir.ConfigPath);

        Assert.Equal(0, rc);
        Assert.Contains("No smart-card readers detected", console.Output);
    }

    [Fact]
    public async Task Menu_ListReadersWithReaders_ShowsTable()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        using var reader = new ReaderScope(() => new List<string> { "ACR122U Reader 0" });
        Input.PushChoice(console, 5);
        Input.PushChoice(console, 6);

        int rc = await AppRunner.Run("--config", dir.ConfigPath);

        Assert.Equal(0, rc);
        Assert.Contains("ACR122U Reader 0", console.Output);
    }

    [Fact]
    public async Task Menu_RemoveMapping_SelectsAndRemoves()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        var cfg = new BridgeConfig();
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7", Code = "E0040001ABCDEF12", Name = "Mine" });
        ConfigStore.Save(cfg, dir.ConfigPath);
        Input.PushChoice(console, 2);
        Input.PushChoice(console, 0);
        Input.PushChoice(console, 6);

        int rc = await AppRunner.Run("--config", dir.ConfigPath);

        Assert.Equal(0, rc);
        Assert.Empty(ConfigStore.Load(dir.ConfigPath).Cards);
    }

    [Fact]
    public async Task Menu_TestReadWithReader_ShowsUid()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        using var reader = new ReaderScope(() => new List<string> { "ACR122U Reader 0" }, _ => "04A2B3C4D5E6F7");
        var cfg = new BridgeConfig();
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7", Code = "E0040001ABCDEF12", Name = "Mine" });
        ConfigStore.Save(cfg, dir.ConfigPath);
        Input.PushChoice(console, 4);
        Input.PushChoice(console, 6);

        int rc = await AppRunner.Run("--config", dir.ConfigPath);

        Assert.Equal(0, rc);
        Assert.Contains("04A2B3C4D5E6F7", console.Output);
        Assert.Contains("Maps to", console.Output);
    }

    [Fact]
    public async Task Menu_RemoveMappingWithNoCards_ShowsMessage()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        Input.PushChoice(console, 2);
        Input.PushChoice(console, 6);

        int rc = await AppRunner.Run("--config", dir.ConfigPath);

        Assert.Equal(0, rc);
        Assert.Contains("No mappings yet", console.Output);
    }

    [Fact]
    public async Task Menu_AddCardWithNoReader_ShowsMessage()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        using var reader = new ReaderScope(() => new List<string>());
        Input.PushChoice(console, 1);
        Input.PushChoice(console, 6);

        int rc = await AppRunner.Run("--config", dir.ConfigPath);

        Assert.Equal(1, rc);
        Assert.Contains("No card reader detected", console.Output);
    }

    [Fact]
    public async Task Menu_TestReadWithNoReader_ShowsMessage()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        using var reader = new ReaderScope(() => new List<string>());
        Input.PushChoice(console, 4);
        Input.PushChoice(console, 6);

        int rc = await AppRunner.Run("--config", dir.ConfigPath);

        Assert.Equal(0, rc);
        Assert.Contains("No card reader detected", console.Output);
    }

    [Fact]
    public async Task Menu_EditSettings_SavesAndReturns()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        Input.PushChoice(console, 3);
        console.Console.Input.PushTextWithEnter("10.0.0.9");
        console.Console.Input.PushTextWithEnter("1234");
        console.Console.Input.PushTextWithEnter("");
        console.Console.Input.PushTextWithEnter("");
        Input.PushChoice(console, 0);
        Input.PushChoice(console, 1);
        console.Console.Input.PushTextWithEnter("");
        Input.PushChoice(console, 6);

        int rc = await AppRunner.Run("--config", dir.ConfigPath);

        Assert.Equal(0, rc);
        Assert.Equal("10.0.0.9", ConfigStore.Load(dir.ConfigPath).ApiHost);
    }

    [Fact]
    public async Task Menu_StartBridgeWithNoReader_ReturnsToMenu()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        using var reader = new ReaderScope(() => new List<string>());
        Input.PushChoice(console, 0);
        Input.PushChoice(console, 6);

        int rc = await AppRunner.Run("--config", dir.ConfigPath);

        Assert.Equal(0, rc);
        Assert.Contains("No compatible card reader detected", console.Output);
    }
}
