using CardInBridge.SmartReader;
using Spectre.Console;
using Spectre.Console.Testing;

namespace CardInBridge.Tests;

/// <summary>Swaps the global AnsiConsole for a TestConsole, restoring the original on dispose.</summary>
internal sealed class ConsoleScope : IDisposable
{
    private readonly IAnsiConsole _original;

    public TestConsole Console { get; }

    public ConsoleScope()
    {
        _original = AnsiConsole.Console;
        Console = new TestConsole();
        Console.Interactive();
        AnsiConsole.Console = Console;
    }

    public string Output => Console.Output.ToString();

    public void Dispose() => AnsiConsole.Console = _original;
}

/// <summary>Redirects <see cref="Console.Error"/> to a <see cref="StringWriter"/>, restoring the original on dispose.</summary>
internal sealed class ErrorScope : IDisposable
{
    private readonly TextWriter _original;

    public StringWriter Error { get; } = new();

    public ErrorScope()
    {
        _original = Console.Error;
        Console.SetError(Error);
    }

    public void Dispose()
    {
        Console.SetError(_original);
        Error.Dispose();
    }
}

/// <summary>Overrides the ReaderPicker test seams, restoring them on dispose.</summary>
internal sealed class ReaderScope : IDisposable
{
    private readonly Func<List<string>> _readers;
    private readonly Func<string, string?> _readUid;

    public ReaderScope(Func<List<string>>? readers = null, Func<string, string?>? readUid = null)
    {
        _readers = ReaderPicker.ListReadersSource;
        _readUid = ReaderPicker.ReadUidSource;
        if (readers is not null)
            ReaderPicker.ListReadersSource = readers;
        if (readUid is not null)
            ReaderPicker.ReadUidSource = readUid;
    }

    public void Dispose()
    {
        ReaderPicker.ListReadersSource = _readers;
        ReaderPicker.ReadUidSource = _readUid;
    }
}

/// <summary>Creates a unique temp directory for a test and removes it on dispose.</summary>
internal sealed class TempDir : IDisposable
{
    public string Path { get; }

    public TempDir()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "CardInBridge.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string ConfigPath => System.IO.Path.Combine(Path, "cardmap.json");

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch
        {
        }
    }
}

/// <summary>Pushes the key sequence that selects the item at <paramref name="index"/> in a SelectionPrompt.</summary>
internal static class Input
{
    public static void PushChoice(ConsoleScope console, int index)
    {
        for (int i = 0; i < index; i++)
            console.Console.Input.PushKey(ConsoleKey.DownArrow);
        console.Console.Input.PushTextWithEnter("");
    }
}
