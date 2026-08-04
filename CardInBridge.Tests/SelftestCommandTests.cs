using CardInBridge.Config;

namespace CardInBridge.Tests;

public class SelftestCommandTests
{
    private const string OkBody = """{ "id": __ID__, "errors": [], "data": [true] }""";
    private const string ErrorBody = """{ "id": __ID__, "errors": ["card rejected"], "data": [] }""";

    private static BridgeConfig ConfigWithServer(MinimalSpiceServer server, string? defaultCode = null) =>
        new()
        {
            ApiHost = "127.0.0.1",
            ApiPort = server.Port,
            DefaultCode = defaultCode ?? "",
        };

    [Fact]
    public async Task Selftest_NoCode_ReturnsUsageError()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();

        int rc = await AppRunner.Run("selftest", "--config", dir.ConfigPath);

        Assert.Equal(2, rc);
        Assert.Contains("No valid code to insert", console.Output);
    }

    [Fact]
    public async Task Selftest_InsertSucceeds_ReturnsOk()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        await using var server = new MinimalSpiceServer(call => OkBody);
        ConfigStore.Save(ConfigWithServer(server), dir.ConfigPath);

        int rc = await AppRunner.Run("selftest", "--config", dir.ConfigPath, "--code", "e0040001abcdef12");

        Assert.Equal(0, rc);
        Assert.Contains("card inserted", console.Output);
    }

    [Fact]
    public async Task Selftest_UsesDefaultCodeFromConfig()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        await using var server = new MinimalSpiceServer(call => OkBody);
        ConfigStore.Save(ConfigWithServer(server, "E0040001ABCDEF12"), dir.ConfigPath);

        int rc = await AppRunner.Run("selftest", "--config", dir.ConfigPath);

        Assert.Equal(0, rc);
        Assert.Contains("E0040001ABCDEF12", console.Output);
    }

    [Fact]
    public async Task Selftest_ServerError_ReturnsOne()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        await using var server = new MinimalSpiceServer(call => ErrorBody);
        ConfigStore.Save(ConfigWithServer(server), dir.ConfigPath);

        int rc = await AppRunner.Run("selftest", "--config", dir.ConfigPath, "--code", "E0040001ABCDEF12");

        Assert.Equal(1, rc);
        Assert.Contains("Server error", console.Output);
    }

    [Fact]
    public async Task Selftest_ConnectionClosed_ReturnsOne()
    {
        using var console = new ConsoleScope();
        using var dir = new TempDir();
        await using var server = new MinimalSpiceServer(call => null);
        ConfigStore.Save(ConfigWithServer(server), dir.ConfigPath);

        int rc = await AppRunner.Run("selftest", "--config", dir.ConfigPath, "--code", "E0040001ABCDEF12");

        Assert.Equal(1, rc);
        Assert.Contains("Connection error", console.Output);
    }
}
