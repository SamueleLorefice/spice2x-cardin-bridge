using System.Text.Json;

namespace CardInBridge.Config;

/// <summary>Loads and persists <see cref="BridgeConfig"/>, handling the legacy file location.</summary>
public static class ConfigStore
{
    /// <summary>The canonical config file (roaming user profile).</summary>
    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CardInBridge", "cardmap.json");

    /// <summary>Where the original single-project version stored its config (next to the exe).</summary>
    private static string LegacyPath =>
        Path.Combine(AppContext.BaseDirectory, "cardmap.json");

    /// <summary>
    /// If the new location has no config yet but the legacy one does, copy it over once.
    /// Returns <see langword="true"/> when a migration happened.
    /// </summary>
    public static bool MigrateFromLegacy() => MigrateFromLegacy(LegacyPath, DefaultPath);

    internal static bool MigrateFromLegacy(string legacyPath, string targetPath)
    {
        try
        {
            if (File.Exists(targetPath) || !File.Exists(legacyPath))
                return false;

            var dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            File.Copy(legacyPath, targetPath, overwrite: false);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Loads the config (or a default when missing/unparseable).</summary>
    /// <param name="overridePath">Explicit config path; defaults to <see cref="DefaultPath"/>.</param>
    public static BridgeConfig Load(string? overridePath = null)
    {
        string path = overridePath ?? DefaultPath;
        try
        {
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                var cfg = BridgeConfig.FromJson(json);
                if (cfg is not null)
                    return cfg;
            }
        }
        catch (JsonException ex)
        {
            Console.Error.WriteLine($"[config] {path} is invalid: {ex.Message}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[config] failed to read {path}: {ex.Message}");
        }
        return new BridgeConfig();
    }

    /// <summary>
    /// Persists the config, creating parent directories as needed. Returns <see langword="false"/>
    /// (and reports the failure) when the write did not succeed, so callers never report a
    /// false-success message.
    /// </summary>
    public static bool Save(BridgeConfig config, string? overridePath = null)
    {
        string path = overridePath ?? DefaultPath;
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(path, config.ToJson());
            return true;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[config] failed to write {path}: {ex.Message}");
            return false;
        }
    }
}