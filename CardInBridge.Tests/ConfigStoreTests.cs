using CardInBridge.Config;

namespace CardInBridge.Tests;

public class ConfigStoreTests
{
    [Fact]
    public void DefaultPath_PointsIntoRoamingProfile()
    {
        Assert.EndsWith(Path.Combine("CardInBridge", "cardmap.json"), ConfigStore.DefaultPath);
    }

    [Fact]
    public void Load_ReturnsDefaultWhenFileMissing()
    {
        using var dir = new TempDir();

        var cfg = ConfigStore.Load(dir.ConfigPath);

        Assert.Equal("127.0.0.1", cfg.ApiHost);
        Assert.Equal(1337, cfg.ApiPort);
    }

    [Fact]
    public void Load_ReadsExistingConfig()
    {
        using var dir = new TempDir();
        ConfigStore.Save(new BridgeConfig { ApiHost = "1.2.3.4", ApiPort = 9000 }, dir.ConfigPath);

        var cfg = ConfigStore.Load(dir.ConfigPath);

        Assert.Equal("1.2.3.4", cfg.ApiHost);
        Assert.Equal(9000, cfg.ApiPort);
    }

    [Fact]
    public void Load_ReturnsDefaultAndLogsErrorForInvalidJson()
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.ConfigPath, "{ not valid json");
        using var err = new ErrorScope();

        var cfg = ConfigStore.Load(dir.ConfigPath);

        Assert.Equal("127.0.0.1", cfg.ApiHost);
        Assert.Contains("[config]", err.Error.ToString());
    }

    [Fact]
    public void Load_ReturnsDefaultAndLogsErrorWhenFileCannotBeRead()
    {
        using var dir = new TempDir();
        using (var fs = new FileStream(dir.ConfigPath, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var err = new ErrorScope())
        {
            var cfg = ConfigStore.Load(dir.ConfigPath);

            Assert.Equal("127.0.0.1", cfg.ApiHost);
            Assert.Contains("failed to read", err.Error.ToString());
        }
    }

    [Fact]
    public void Save_WritesFileAndCreatesDirectories()
    {
        using var dir = new TempDir();
        string nested = Path.Combine(dir.Path, "a", "b", "cardmap.json");

        bool saved = ConfigStore.Save(new BridgeConfig { ApiPort = 4321 }, nested);

        Assert.True(saved);
        var cfg = ConfigStore.Load(nested);
        Assert.Equal(4321, cfg.ApiPort);
    }

    [Fact]
    public void Save_LogsErrorAndReturnsFalseWhenItCannotWrite()
    {
        using var dir = new TempDir();
        string blocker = Path.Combine(dir.Path, "blocker");
        File.WriteAllText(blocker, "x");
        using var err = new ErrorScope();

        bool saved = ConfigStore.Save(new BridgeConfig(), Path.Combine(blocker, "sub", "cardmap.json"));

        Assert.False(saved);
        Assert.Contains("[config]", err.Error.ToString());
    }

    [Fact]
    public void MigrateFromLegacy_CopiesWhenLegacyExistsAndTargetMissing()
    {
        using var dir = new TempDir();
        string legacy = Path.Combine(dir.Path, "legacy.json");
        string target = Path.Combine(dir.Path, "sub", "cardmap.json");
        File.WriteAllText(legacy, "{}");

        bool migrated = ConfigStore.MigrateFromLegacy(legacy, target);

        Assert.True(migrated);
        Assert.True(File.Exists(target));
        Assert.Equal("{}", File.ReadAllText(target));
    }

    [Fact]
    public void MigrateFromLegacy_ReturnsFalseWhenLegacyMissing()
    {
        using var dir = new TempDir();

        bool migrated = ConfigStore.MigrateFromLegacy(
            Path.Combine(dir.Path, "nope.json"),
            Path.Combine(dir.Path, "cardmap.json"));

        Assert.False(migrated);
        Assert.False(File.Exists(Path.Combine(dir.Path, "cardmap.json")));
    }

    [Fact]
    public void MigrateFromLegacy_DoesNotOverwriteExistingTarget()
    {
        using var dir = new TempDir();
        string legacy = Path.Combine(dir.Path, "legacy.json");
        string target = Path.Combine(dir.Path, "cardmap.json");
        File.WriteAllText(legacy, "legacy");
        File.WriteAllText(target, "target");

        bool migrated = ConfigStore.MigrateFromLegacy(legacy, target);

        Assert.False(migrated);
        Assert.Equal("target", File.ReadAllText(target));
    }

    [Fact]
    public void MigrateFromLegacy_ReturnsFalseOnCopyFailure()
    {
        using var dir = new TempDir();
        string legacy = Path.Combine(dir.Path, "legacy.json");
        string blocker = Path.Combine(dir.Path, "blocker");
        File.WriteAllText(legacy, "{}");
        File.WriteAllText(blocker, "x");

        bool migrated = ConfigStore.MigrateFromLegacy(
            legacy,
            Path.Combine(blocker, "sub", "cardmap.json"));

        Assert.False(migrated);
    }
}
