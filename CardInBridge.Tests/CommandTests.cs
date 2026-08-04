using CardInBridge.Config;

namespace CardInBridge.Tests;

public class CommandTests
{
    [Fact]
    public async Task Bridge_NoReader_ReturnsError()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        using var reader = new ReaderScope(() => new List<string>());

        int rc = await AppRunner.Run("bridge", "--config", dir.ConfigPath);

        Assert.Equal(1, rc);
        Assert.Contains("No compatible card reader detected", console.Output);
    }

    [Fact]
    public async Task Map_PrintsMappingsAndSettings()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        var cfg = new BridgeConfig { ApiHost = "192.168.1.50", ApiPort = 8443 };
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7", Code = "E0040001ABCDEF12", Name = "Player Card" });
        ConfigStore.Save(cfg, dir.ConfigPath);

        int rc = await AppRunner.Run("map", "--config", dir.ConfigPath);

        Assert.Equal(0, rc);
        Assert.Contains("04A2B3C4D5E6F7", console.Output);
        Assert.Contains("E0040001ABCDEF12", console.Output);
        Assert.Contains("192.168.1.50", console.Output);
    }

    [Fact]
    public async Task Map_EmptyConfig_ShowsNoMappings()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();

        int rc = await AppRunner.Run("map", "--config", dir.ConfigPath);

        Assert.Equal(0, rc);
        Assert.Contains("(none)", console.Output);
    }

    [Fact]
    public async Task Add_AddsNewMapping()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();

        int rc = await AppRunner.Run(
            "add", "--config", dir.ConfigPath,
            "04a2b3c4d5e6f7", "e0040001abcdef12", "--name", "Test Card");

        Assert.Equal(0, rc);
        Assert.Contains("Saved", console.Output);
        var cfg = ConfigStore.Load(dir.ConfigPath);
        var card = Assert.Single(cfg.Cards);
        Assert.Equal("04A2B3C4D5E6F7", card.Uid);
        Assert.Equal("E0040001ABCDEF12", card.Code);
        Assert.Equal("Test Card", card.Name);
    }

    [Fact]
    public async Task Add_RejectsInvalidCode()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();

        int rc = await AppRunner.Run("add", "--config", dir.ConfigPath, "04A2B3C4D5E6F7", "NOTHEX");

        Assert.Equal(2, rc);
        Assert.Contains("16 hex", console.Output);
        Assert.Empty(ConfigStore.Load(dir.ConfigPath).Cards);
    }

    [Fact]
    public async Task Add_ReplacesExistingMapping()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        var cfg = new BridgeConfig();
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7", Code = "E0040001ABCDEF12", Name = "Old" });
        ConfigStore.Save(cfg, dir.ConfigPath);

        int rc = await AppRunner.Run("add", "--config", dir.ConfigPath, "04A2B3C4D5E6F7", "E0040002ABCDEF12");

        Assert.Equal(0, rc);
        Assert.Contains("Replacing existing mapping", console.Output);
        var loaded = ConfigStore.Load(dir.ConfigPath);
        var card = Assert.Single(loaded.Cards);
        Assert.Equal("E0040002ABCDEF12", card.Code);
    }

    [Fact]
    public async Task Remove_RemovesExistingMapping()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        var cfg = new BridgeConfig();
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7", Code = "E0040001ABCDEF12" });
        ConfigStore.Save(cfg, dir.ConfigPath);

        int rc = await AppRunner.Run("remove", "--config", dir.ConfigPath, "04A2B3C4D5E6F7");

        Assert.Equal(0, rc);
        Assert.Contains("Removed mapping", console.Output);
        Assert.Empty(ConfigStore.Load(dir.ConfigPath).Cards);
    }

    [Fact]
    public async Task Remove_ReportsMissingMapping()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();

        int rc = await AppRunner.Run("remove", "--config", dir.ConfigPath, "04A2B3C4D5E6F7");

        Assert.Equal(1, rc);
        Assert.Contains("No mapping found", console.Output);
    }

    [Fact]
    public async Task Settings_SavesEditedConfig()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        console.Console.Input.PushTextWithEnter("10.0.0.9");
        console.Console.Input.PushTextWithEnter("1234");
        console.Console.Input.PushTextWithEnter("");
        console.Console.Input.PushTextWithEnter("");
        Input.PushChoice(console, 0);
        Input.PushChoice(console, 1);
        console.Console.Input.PushTextWithEnter("");

        int rc = await AppRunner.Run("settings", "--config", dir.ConfigPath);

        Assert.Equal(0, rc);
        Assert.Contains("Settings saved", console.Output);
        var cfg = ConfigStore.Load(dir.ConfigPath);
        Assert.Equal("10.0.0.9", cfg.ApiHost);
        Assert.Equal(1234, cfg.ApiPort);
    }

    [Fact]
    public async Task Scan_NoReader_ReturnsError()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        using var reader = new ReaderScope(() => new List<string>());

        int rc = await AppRunner.Run("scan", "--config", dir.ConfigPath);

        Assert.Equal(1, rc);
        Assert.Contains("No card reader detected", console.Output);
    }

    [Fact]
    public async Task Scan_Timeout_ReturnsError()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        using var reader = new ReaderScope(() => new List<string> { "ACR122U Reader 0" }, _ => null);

        int rc = await AppRunner.Run("scan", "--config", dir.ConfigPath, "--timeout", "0");

        Assert.Equal(1, rc);
        Assert.Contains("No card detected", console.Output);
    }

    [Fact]
    public async Task Scan_FoundUnmappedCard_ReturnsOk()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        using var reader = new ReaderScope(() => new List<string> { "ACR122U Reader 0" }, _ => "04A2B3C4D5E6F7");

        int rc = await AppRunner.Run("scan", "--config", dir.ConfigPath, "--timeout", "1");

        Assert.Equal(0, rc);
        Assert.Contains("04A2B3C4D5E6F7", console.Output);
        Assert.Contains("No mapping", console.Output);
    }

    [Fact]
    public async Task Scan_FoundMappedCard_ShowsCode()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        using var reader = new ReaderScope(() => new List<string> { "ACR122U Reader 0" }, _ => "04A2B3C4D5E6F7");
        var cfg = new BridgeConfig();
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7", Code = "E0040001ABCDEF12", Name = "Mine" });
        ConfigStore.Save(cfg, dir.ConfigPath);

        int rc = await AppRunner.Run("scan", "--config", dir.ConfigPath, "--timeout", "1");

        Assert.Equal(0, rc);
        Assert.Contains("E0040001ABCDEF12", console.Output);
    }

    [Fact]
    public async Task List_NoReaders_ReturnsError()
    {
        using var console = new ConsoleScope();
        using var reader = new ReaderScope(() => new List<string>());

        int rc = await AppRunner.Run("list");

        Assert.Equal(1, rc);
        Assert.Contains("No smart-card readers detected", console.Output);
    }

    [Fact]
    public async Task List_ShowsReadersAndPickedDefault()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        using var reader = new ReaderScope(() => new List<string> { "ACR122U Reader 0", "Second Reader" });

        int rc = await AppRunner.Run("list", "--config", dir.ConfigPath);

        Assert.Equal(0, rc);
        Assert.Contains("ACR122U Reader 0", console.Output);
        Assert.Contains("Second Reader", console.Output);
    }

    [Fact]
    public async Task Buzz_InvalidState_ReturnsUsageError()
    {
        using var console = new ConsoleScope();

        int rc = await AppRunner.Run("buzz", "sideways");

        Assert.Equal(2, rc);
        Assert.Contains("Usage: buzz", console.Output);
    }

    [Fact]
    public async Task Buzz_NoReader_ReturnsError()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        using var reader = new ReaderScope(() => new List<string>());

        int rc = await AppRunner.Run("buzz", "--config", dir.ConfigPath, "on");

        Assert.Equal(1, rc);
        Assert.Contains("No card reader detected", console.Output);
    }

    [Fact]
    public async Task Buzz_OffNoReader_ReturnsError()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        using var reader = new ReaderScope(() => new List<string>());

        int rc = await AppRunner.Run("buzz", "--config", dir.ConfigPath, "off");

        Assert.Equal(1, rc);
        Assert.Contains("No card reader detected", console.Output);
    }
}
