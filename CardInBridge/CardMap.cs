using System.Text.Json;
using System.Text.RegularExpressions;

namespace CardInBridge;

/// <summary>A single physical-card -> E004 code mapping.</summary>
public sealed class CardEntry
{
    /// <summary>Physical card UID (uppercase hex, e.g. "04A2B3C4D5E6F7").</summary>
    public string Uid { get; set; } = "";

    /// <summary>16-hex-char e-AMUSEMENT code sent to the game (e.g. "E00401ABCDEF1234").</summary>
    public string Code { get; set; } = "";

    /// <summary>Human-friendly label shown in the management UI.</summary>
    public string Name { get; set; } = "";

    public override string ToString() => $"{Name,-20} {Uid,-16} -> {Code}";
}

/// <summary>Persistent configuration: API connection + UID-to-code map.</summary>
public sealed class CardMapConfig
{
    public string ApiHost { get; set; } = "127.0.0.1";
    public int ApiPort { get; set; } = 1337;
    public string ApiPassword { get; set; } = "";
    public string Reader { get; set; } = "";
    public int Player { get; set; } = 0;

    /// <summary>If non-empty and a tapped card has no mapping, insert this code instead.</summary>
    public string DefaultCode { get; set; } = "";

    public List<CardEntry> Cards { get; set; } = new();

    private static readonly Regex CodePattern = new("^[0-9A-Fa-f]{16}$", RegexOptions.Compiled);

    public static bool IsValidCode(string code) => CodePattern.IsMatch(code);

    public static string NormalizeUid(string uid) => uid.Trim().ToUpperInvariant();

    public CardEntry? FindByUid(string uid)
    {
        string norm = NormalizeUid(uid);
        return Cards.FirstOrDefault(c => string.Equals(NormalizeUid(c.Uid), norm, StringComparison.Ordinal));
    }

    public static string ConfigPath => System.IO.Path.Combine(AppContext.BaseDirectory, "cardmap.json");

    public static CardMapConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                var cfg = JsonSerializer.Deserialize<CardMapConfig>(json, Options);
                if (cfg != null)
                    return cfg;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[config] failed to read {ConfigPath}: {ex.Message}");
        }
        return new CardMapConfig();
    }

    public void Save()
    {
        var json = JsonSerializer.Serialize(this, Options);
        File.WriteAllText(ConfigPath, json);
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
    };
}
