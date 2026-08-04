using System.Text;
using Spectre.Console;

namespace CardInBridge.Ui;

/// <summary>
/// Central color palette and tiny markup helpers shared by the whole TUI.
/// Colors are truecolor; Spectre degrades them automatically on older terminals.
/// </summary>
public static class Theme
{
    // Palette ("arcade cabinet at dusk").
    public static readonly Color Background = new(14, 18, 32);
    public static readonly Color Panel = new(21, 26, 38);
    public static readonly Color Border = new(30, 42, 62);
    public static readonly Color Text = new(226, 232, 240);
    public static readonly Color Dim = new(100, 116, 139);
    public static readonly Color Grey = new(148, 163, 184);
    public static readonly Color Cyan = new(34, 211, 238);
    public static readonly Color Violet = new(167, 139, 250);
    public static readonly Color Magenta = new(232, 121, 249);
    public static readonly Color Green = new(52, 211, 153);
    public static readonly Color Amber = new(251, 191, 36);
    public static readonly Color Red = new(248, 113, 113);

    /// <summary>Clears the terminal before switching between screens (no-op when output is redirected).</summary>
    public static void Clear()
    {
        if (AnsiConsole.Profile.Capabilities.Interactive)
            AnsiConsole.Clear();
    }

    /// <summary>Markup color token for a palette color, e.g. <c>#22d3ee</c>.</summary>
    public static string Hex(Color color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";

    /// <summary>A <see cref="Spectre.Console.Style"/> built from a palette color.</summary>
    public static Style Style(Color color, Decoration decoration = Decoration.None) =>
        new(color, decoration: decoration);

    // Feedback lines.
    public static string Ok(string message) => $"[{Hex(Green)}]✓[/] {message}";
    public static string Warn(string message) => $"[{Hex(Amber)}]⚠[/] {message}";
    public static string Err(string message) => $"[{Hex(Red)}]✖[/] {message}";
    public static string Info(string message) => $"[{Hex(Grey)}]ℹ[/] {message}";

    // Status dots: ● on, ◌ off, red on error.
    public static string Dot(bool on, bool ok = true) =>
        on ? $"[{Hex(ok ? Green : Red)}]●[/]" : $"[{Hex(Dim)}]◌[/]";

    // Log-tag chip colors.
    public static string TagColor(string tag) => tag switch
    {
        "api" => Hex(Cyan),
        "tap" => Hex(Magenta),
        "buzz" => Hex(Amber),
        "reader" => Hex(Violet),
        "bridge" => Hex(Violet),
        "error" => Hex(Red),
        _ => Hex(Dim),
    };

    /// <summary>Renders a <c>[[tag]]</c> log prefix as a colored <c>[tag]</c> chip.</summary>
    public static string Tag(string tag) => $"[{TagColor(tag)}][[{tag}]][/]";

    /// <summary>Interpolates <paramref name="text"/> across a two-color gradient (decorative use only).</summary>
    public static string Gradient(string text, Color start, Color end)    {
        var sb = new StringBuilder();
        for (int i = 0; i < text.Length; i++)
        {
            double t = text.Length == 1 ? 0 : (double)i / (text.Length - 1);
            sb.Append($"[{Hex(Lerp(start, end, t))}]{text[i]}[/]");
        }
        return sb.ToString();
    }

    /// <summary>A two-tone cyan→violet divider segment.</summary>
    public static string GradientSpan(int width)
    {
        int half = Math.Max(0, width / 2);
        return $"[{Hex(Cyan)}]{new string('─', half)}[/][{Hex(Violet)}]{new string('─', width - half)}[/]";
    }

    private static Color Lerp(Color a, Color b, double t) => new(
        (byte)(a.R + (b.R - a.R) * t),
        (byte)(a.G + (b.G - a.G) * t),
        (byte)(a.B + (b.B - a.B) * t));
}
