using System.Text.Json;
using System.Text.Json.Serialization;

namespace CardInBridge.Config;

/// <summary>A single physical-card -&gt; e-AMUSEMENT code mapping.</summary>
public sealed class CardEntry
{
    /// <summary>Physical card UID (uppercase hex, e.g. "04A2B3C4D5E6F7").</summary>
    public string Uid { get; set; } = "";

    /// <summary>16-hex-char e-AMUSEMENT code sent to the game (e.g. "E00401ABCDEF1234").</summary>
    public string Code { get; set; } = "";

    /// <summary>Human-friendly label shown in the management UI.</summary>
    public string Name { get; set; } = "";
}

/// <summary>Persistent configuration: API connection + physical-card to code map.</summary>
public sealed class BridgeConfig
{
    public string ApiHost { get; set; } = "127.0.0.1";
    public int ApiPort { get; set; } = 1337;
    public string ApiPassword { get; set; } = "";
    public string Reader { get; set; } = "";
    public int Player { get; set; } = 0;

    /// <summary>If non-empty and a tapped card has no mapping, insert this code instead.</summary>
    public string DefaultCode { get; set; } = "";

    /// <summary>When true, the bridge tells the reader to stay silent on card detection.</summary>
    public bool MuteBuzzer { get; set; }

    public List<CardEntry> Cards { get; set; } = new();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    internal JsonSerializerOptions SerializerOptions => JsonOptions;

    public static bool IsValidCode(string code) => code.Length == 16 && code.All(Uri.IsHexDigit);

    public static string NormalizeUid(string uid) => uid.Trim().ToUpperInvariant();

    public CardEntry? FindByUid(string uid)
    {
        string norm = NormalizeUid(uid);
        return Cards.FirstOrDefault(c => string.Equals(NormalizeUid(c.Uid), norm, StringComparison.Ordinal));
    }

    public int RemoveByUid(string uid)
    {
        string norm = NormalizeUid(uid);
        return Cards.RemoveAll(c => string.Equals(NormalizeUid(c.Uid), norm, StringComparison.Ordinal));
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static BridgeConfig? FromJson(string json) =>
        JsonSerializer.Deserialize<BridgeConfig>(json, JsonOptions);
}