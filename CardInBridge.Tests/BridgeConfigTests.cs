using CardInBridge.Config;

namespace CardInBridge.Tests;

public class BridgeConfigTests
{
    [Theory]
    [InlineData("E0040001ABCDEF12", true)]
    [InlineData("e0040001abcdef12", true)]
    [InlineData("1234567890ABCDE", false)]
    [InlineData("1234567890ABCDEF1", false)]
    [InlineData("ZZZZ0001ABCDEF12", false)]
    [InlineData("", false)]
    public void IsValidCode_ValidatesLengthAndHexChars(string code, bool expected)
    {
        Assert.Equal(expected, BridgeConfig.IsValidCode(code));
    }

    [Fact]
    public void NormalizeUid_TrimsAndUppercases()
    {
        Assert.Equal("04A2B3C4D5E6F7", BridgeConfig.NormalizeUid(" 04a2b3c4d5e6f7 "));
    }

    [Fact]
    public void FindByUid_MatchesCaseInsensitively()
    {
        var cfg = new BridgeConfig();
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7", Code = "E0040001ABCDEF12", Name = "Mine" });

        var entry = cfg.FindByUid("04a2b3c4d5e6f7");

        Assert.NotNull(entry);
        Assert.Equal("Mine", entry!.Name);
    }

    [Fact]
    public void FindByUid_NormalizesWhitespaceOnQuery()
    {
        var cfg = new BridgeConfig();
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7" });

        Assert.NotNull(cfg.FindByUid("  04a2b3c4d5e6f7  "));
    }

    [Fact]
    public void FindByUid_ReturnsNullWhenNoMatch()
    {
        var cfg = new BridgeConfig();
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7" });

        Assert.Null(cfg.FindByUid("1111111111111111"));
    }

    [Fact]
    public void ToJson_RoundTripsEveryField()
    {
        var cfg = new BridgeConfig
        {
            ApiHost = "10.0.0.5",
            ApiPort = 9000,
            ApiPassword = "secret",
            Reader = "ACR122U Reader 0",
            Player = 1,
            DefaultCode = "E0040001ABCDEF12",
            MuteBuzzer = true,
        };
        cfg.Cards.Add(new CardEntry { Uid = "04A2B3C4D5E6F7", Code = "E0040001ABCDEF12", Name = "Test" });

        var parsed = BridgeConfig.FromJson(cfg.ToJson());

        Assert.NotNull(parsed);
        Assert.Equal("10.0.0.5", parsed!.ApiHost);
        Assert.Equal(9000, parsed.ApiPort);
        Assert.Equal("secret", parsed.ApiPassword);
        Assert.Equal("ACR122U Reader 0", parsed.Reader);
        Assert.Equal(1, parsed.Player);
        Assert.Equal("E0040001ABCDEF12", parsed.DefaultCode);
        Assert.True(parsed.MuteBuzzer);
        var card = Assert.Single(parsed.Cards);
        Assert.Equal("04A2B3C4D5E6F7", card.Uid);
        Assert.Equal("E0040001ABCDEF12", card.Code);
        Assert.Equal("Test", card.Name);
    }

    [Fact]
    public void FromJson_ReturnsNullForJsonNull()
    {
        Assert.Null(BridgeConfig.FromJson("null"));
    }

    [Fact]
    public void FromJson_IsCaseInsensitiveOnPropertyNames()
    {
        var parsed = BridgeConfig.FromJson("""{ "apiHost": "9.9.9.9", "apiPort": 7777 }""");

        Assert.NotNull(parsed);
        Assert.Equal("9.9.9.9", parsed!.ApiHost);
        Assert.Equal(7777, parsed.ApiPort);
    }

    [Fact]
    public void SerializerOptions_AreCaseInsensitive()
    {
        var cfg = new BridgeConfig();

        Assert.True(cfg.SerializerOptions.PropertyNameCaseInsensitive);
    }

    [Fact]
    public void DefaultConfig_HasExpectedDefaults()
    {
        var cfg = new BridgeConfig();

        Assert.Equal("127.0.0.1", cfg.ApiHost);
        Assert.Equal(1337, cfg.ApiPort);
        Assert.Equal("", cfg.ApiPassword);
        Assert.Equal("", cfg.Reader);
        Assert.Equal(0, cfg.Player);
        Assert.Equal("", cfg.DefaultCode);
        Assert.False(cfg.MuteBuzzer);
        Assert.Empty(cfg.Cards);
    }
}
