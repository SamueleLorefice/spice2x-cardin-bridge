namespace CardInBridge;

/// <summary>Monitors a PC/SC reader for card present/removed transitions.</summary>
internal sealed class CardMonitor : IDisposable
{
    private readonly string _reader;
    private readonly IntPtr _context;
    private readonly TimeSpan _timeout = TimeSpan.FromMilliseconds(1000);
    private readonly CancellationTokenSource _cts = new();

    private IntPtr _readerNamePtr;
    private WinSCard.SCardReaderState _state;
    private bool _lastPresent;

    public CardMonitor(string reader)
    {
        _reader = reader;

        uint rc = WinSCard.SCardEstablishContext(WinSCard.SCARD_SCOPE_USER, IntPtr.Zero, IntPtr.Zero, out _context);
        if (rc != WinSCard.SCARD_S_SUCCESS)
            throw new Exception($"SCardEstablishContext failed: 0x{rc:X8}");
    }

    public string Reader => _reader;

    /// <summary>
    /// Runs until the monitor is disposed. Fires <paramref name="onCard"/> when a card is
    /// tapped (with its UID hex, which may be null if the UID could not be read).
    /// Fires <paramref name="onRemoved"/> when the card leaves the reader.
    /// </summary>
    public async Task RunAsync(Func<string?, CancellationToken, Task> onCard, Action<string?> onRemoved, CancellationToken token)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, _cts.Token);
        await Task.Run(() => Loop(onCard, onRemoved, linked.Token), linked.Token);
    }

    private void Loop(Func<string?, CancellationToken, Task> onCard, Action<string?> onRemoved, CancellationToken token)
    {
        _readerNamePtr = System.Runtime.InteropServices.Marshal.StringToCoTaskMemAnsi(_reader);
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
                uint rc = WinSCard.SCardGetStatusChange(_context, (uint)_timeout.TotalMilliseconds, states, 1);

                if (rc == WinSCard.SCARD_E_TIMEOUT)
                    continue;

                if (rc != WinSCard.SCARD_S_SUCCESS)
                {
                    Console.Error.WriteLine($"[monitor] SCardGetStatusChange failed: 0x{rc:X8} ({Describe(rc)}) — retrying in 2s");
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
                    Console.Error.WriteLine($"[monitor] reader '{_reader}' is unavailable/removed");
                    WaitOrCancel(TimeSpan.FromSeconds(2), token);
                }
                else if (changed)
                {
                    if (present && !_lastPresent)
                    {
                        // debounce: give the reader a moment to be ready
                        WaitOrCancel(TimeSpan.FromMilliseconds(250), token);
                        string? uid = WinSCard.ReadUid(_reader);
                        onCard(uid, token).GetAwaiter().GetResult();
                    }
                    else if (!present && _lastPresent)
                    {
                        onRemoved(null);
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
                System.Runtime.InteropServices.Marshal.FreeCoTaskMem(_readerNamePtr);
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
