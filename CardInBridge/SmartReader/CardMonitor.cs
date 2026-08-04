using System.Diagnostics.CodeAnalysis;
using Spectre.Console;

namespace CardInBridge.SmartReader;

/// <summary>Abstraction over a running card-present monitor so the bridge logic is testable.</summary>
internal interface ICardMonitor : IDisposable
{
    /// <summary>The reader name being monitored.</summary>
    string Reader { get; }

    /// <summary>Runs until the monitor is disposed or <paramref name="token"/> is cancelled.</summary>
    Task RunAsync(Func<string?, CancellationToken, Task> onCard, Action onRemoved, CancellationToken token);
}

/// <summary>
/// Monitors a PC/SC reader for card present/removed transitions. Every transition is
/// reported through a log sink so the bridge UI can show what the reader is doing, and
/// <paramref name="onCard"/> fires once per tap with the card UID (hex, or null if the
/// UID could not be read).
/// </summary>
/// <remarks>
/// Detection is a simple poll of the GET-UID read (the same mechanism the <c>scan</c>
/// command uses and the only one proven to work reliably across ACR122U drivers), rather
/// than <c>SCardGetStatusChange</c> state tracking, which some readers/driver stacks fail
/// to report correctly.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class CardMonitor : ICardMonitor
{
    private readonly string _reader;
    private readonly Action<string> _log;
    private readonly TimeSpan _pollTimeout = TimeSpan.FromMilliseconds(250);
    private readonly CancellationTokenSource _cts = new();

    /// <summary>Test seam: swaps the PC/SC read call so the transition loop is testable without hardware.</summary>
    internal Func<string, (string? Uid, string? Error)> ReadUidDetailedSource { get; set; } = WinSCard.ReadUidDetailed;

    public CardMonitor(string reader, Action<string> log)
    {
        _reader = reader;
        _log = log;
    }

    public string Reader => _reader;

    /// <summary>Runs until the monitor is disposed or <paramref name="token"/> is cancelled.</summary>
    public Task RunAsync(Func<string?, CancellationToken, Task> onCard, Action onRemoved, CancellationToken token)
    {
        // The linked source must outlive the task itself: the loop below runs on a
        // background thread and keeps using linked.Token. Disposing it here (as a
        // `using` on this method's scope would) makes every later token registration
        // throw "The CancellationTokenSource has been disposed."
        return Task.Run(() =>
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, _cts.Token);
            Loop(onCard, onRemoved, linked.Token);
        });
    }

    internal void Loop(Func<string?, CancellationToken, Task> onCard, Action onRemoved, CancellationToken token)
    {
        _log($"[[reader]] watching {Markup.Escape(_reader)} — poll {_pollTimeout.TotalMilliseconds:0} ms");
        bool lastPresent = false;
        string lastError = "";
        try
        {
            while (!token.IsCancellationRequested)
            {
                var (uid, error) = ReadUidDetailedSource(_reader);
                if (uid is not null)
                {
                    if (!lastPresent)
                    {
                        _log($"[[reader]] card present: UID {uid}");
                        onCard(uid, token).GetAwaiter().GetResult();
                    }
                    lastPresent = true;
                    lastError = "";
                }
                else
                {
                    if (lastPresent)
                    {
                        _log("[[reader]] card removed");
                        onRemoved();
                    }
                    lastPresent = false;
                    if (!string.IsNullOrEmpty(error) && error != "no card on the reader" && error != lastError)
                    {
                        _log($"[[reader]] {Markup.Escape(error)}");
                        lastError = error;
                    }
                }
                WaitOrCancel(_pollTimeout, token);
            }
        }
        finally
        {
            // Cancellation propagates to the caller (the bridge handles it as a stop).
            _log("[[reader]] monitor stopped");
        }
    }

    private static void WaitOrCancel(TimeSpan delay, CancellationToken token)
    {
        token.WaitHandle.WaitOne(delay);
    }

    public void Dispose()
    {
        _cts.Cancel();
    }
}
