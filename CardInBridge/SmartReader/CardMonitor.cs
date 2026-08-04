using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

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
/// <paramref name="onCard"/> fires once per tap with the card UID (hex, may be null if the
/// UID could not be read).
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class CardMonitor : ICardMonitor
{
    private readonly string _reader;
    private readonly IntPtr _context;
    private readonly Action<string> _log;
    private readonly TimeSpan _pollTimeout = TimeSpan.FromMilliseconds(1000);
    private readonly CancellationTokenSource _cts = new();

    private IntPtr _readerNamePtr;
    private WinSCard.SCardReaderState _state;
    private bool _lastPresent;

    public CardMonitor(string reader, Action<string> log)
    {
        _reader = reader;
        _log = log;

        uint rc = WinSCard.SCardEstablishContext(WinSCard.SCARD_SCOPE_USER, IntPtr.Zero, IntPtr.Zero, out _context);
        if (rc != WinSCard.SCARD_S_SUCCESS)
            throw new InvalidOperationException($"SCardEstablishContext failed: 0x{rc:X8}");
    }

    public string Reader => _reader;

    /// <summary>Runs until the monitor is disposed or <paramref name="token"/> is cancelled.</summary>
    public Task RunAsync(Func<string?, CancellationToken, Task> onCard, Action onRemoved, CancellationToken token)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, _cts.Token);
        return Task.Run(() => Loop(onCard, onRemoved, linked.Token), linked.Token);
    }

    private void Loop(Func<string?, CancellationToken, Task> onCard, Action onRemoved, CancellationToken token)
    {
        _readerNamePtr = Marshal.StringToCoTaskMemAnsi(_reader);
        _state = new WinSCard.SCardReaderState
        {
            szReader = _readerNamePtr,
            pvUserData = IntPtr.Zero,
            dwCurrentState = WinSCard.SCARD_STATE_UNAWARE,
            dwEventState = 0,
            cbAtr = 0,
            atbAtr = new byte[36],
        };
        var states = new[] { _state };

        try
        {
            while (!token.IsCancellationRequested)
            {
                uint rc = WinSCard.SCardGetStatusChange(_context, (uint)_pollTimeout.TotalMilliseconds, states, 1);

                if (rc == WinSCard.SCARD_E_TIMEOUT)
                    continue;

                if (rc != WinSCard.SCARD_S_SUCCESS)
                {
                    _log($"[[reader]] SCardGetStatusChange failed: 0x{rc:X8} ({Describe(rc)}) — retrying");
                    WaitOrCancel(TimeSpan.FromSeconds(2), token);
                    states[0].dwCurrentState = WinSCard.SCARD_STATE_UNAWARE;
                    continue;
                }

                uint ev = states[0].dwEventState;
                bool present = (ev & WinSCard.SCARD_STATE_PRESENT) != 0;
                bool changed = (ev & WinSCard.SCARD_STATE_CHANGED) != 0;
                bool unavailable = (ev & WinSCard.SCARD_STATE_UNAVAILABLE) != 0;

                if (unavailable)
                {
                    _log($"[[reader]] '{_reader}' is unavailable or has been removed");
                    WaitOrCancel(TimeSpan.FromSeconds(2), token);
                }
                else if (changed)
                {
                    if (present && !_lastPresent)
                    {
                        // debounce: give the reader a moment to be ready
                        WaitOrCancel(TimeSpan.FromMilliseconds(250), token);
                        string? uid = WinSCard.ReadUid(_reader);
                        _log(uid is null
                            ? "[[reader]] card present, but UID could not be read"
                            : $"[[reader]] card present: UID {uid}");
                        onCard(uid, token).GetAwaiter().GetResult();
                    }
                    else if (!present && _lastPresent)
                    {
                        _log("[[reader]] card removed");
                        onRemoved();
                    }
                }

                _lastPresent = present;
                // re-arm: current state is now the event state, minus the CHANGED flag
                states[0].dwCurrentState = ev & ~WinSCard.SCARD_STATE_CHANGED;
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (_readerNamePtr != IntPtr.Zero)
            {
                Marshal.FreeCoTaskMem(_readerNamePtr);
                _readerNamePtr = IntPtr.Zero;
            }
        }
    }

    private static void WaitOrCancel(TimeSpan delay, CancellationToken token)
    {
        try
        {
            Thread.Sleep(delay);
        }
        catch (ThreadInterruptedException)
        {
        }
        token.ThrowIfCancellationRequested();
    }

    private static string Describe(uint rc) => rc switch
    {
        WinSCard.SCARD_E_NO_READERS_AVAILABLE => "no readers available",
        WinSCard.SCARD_E_NO_SMARTCARD => "no smartcard",
        WinSCard.SCARD_W_REMOVED_CARD => "card removed",
        _ => $"0x{rc:X8}",
    };

    public void Dispose()
    {
        _cts.Cancel();
        WinSCard.SCardReleaseContext(_context);
    }
}