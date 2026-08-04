using CardInBridge.Config;
using CardInBridge.Services;

namespace CardInBridge.Tests;

public class ConfigEditorTests
{
    [Fact]
    public void Edit_AppliesAllSettings()
    {
        using var console = new ConsoleScope();
        console.Console.Input.PushTextWithEnter("10.1.1.1");
        console.Console.Input.PushTextWithEnter("7000");
        console.Console.Input.PushTextWithEnter("");
        console.Console.Input.PushTextWithEnter("");
        Input.PushChoice(console, 1);
        Input.PushChoice(console, 0);
        console.Console.Input.PushTextWithEnter("e0040001abcdef12");

        var cfg = ConfigEditor.Edit(new BridgeConfig());

        Assert.Equal("10.1.1.1", cfg.ApiHost);
        Assert.Equal(7000, cfg.ApiPort);
        Assert.Equal("", cfg.ApiPassword);
        Assert.Equal("", cfg.Reader);
        Assert.Equal(1, cfg.Player);
        Assert.True(cfg.MuteBuzzer);
        Assert.Equal("E0040001ABCDEF12", cfg.DefaultCode);
    }

    [Fact]
    public void Edit_KeepsExistingPasswordWhenBlank()
    {
        using var console = new ConsoleScope();
        console.Console.Input.PushTextWithEnter("127.0.0.1");
        console.Console.Input.PushTextWithEnter("1337");
        console.Console.Input.PushTextWithEnter("");
        console.Console.Input.PushTextWithEnter("");
        Input.PushChoice(console, 0);
        Input.PushChoice(console, 1);
        console.Console.Input.PushTextWithEnter("");

        var cfg = ConfigEditor.Edit(new BridgeConfig { ApiPassword = "old-pass" });

        Assert.Equal("old-pass", cfg.ApiPassword);
    }

    [Fact]
    public void Edit_RejectsInvalidDefaultCode()
    {
        using var console = new ConsoleScope();
        console.Console.Input.PushTextWithEnter("127.0.0.1");
        console.Console.Input.PushTextWithEnter("1337");
        console.Console.Input.PushTextWithEnter("");
        console.Console.Input.PushTextWithEnter("");
        Input.PushChoice(console, 0);
        Input.PushChoice(console, 1);
        console.Console.Input.PushTextWithEnter("NOTHEX");

        var cfg = ConfigEditor.Edit(new BridgeConfig { DefaultCode = "E0040001ABCDEF12" });

        Assert.Equal("E0040001ABCDEF12", cfg.DefaultCode);
        Assert.Contains("Invalid code", console.Output);
    }
}
