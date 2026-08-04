using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace CardInBridge.SmartReader;

/// <summary>Thin P/Invoke wrapper around winscard.dll (Windows Smart Card / PC/SC).</summary>
[ExcludeFromCodeCoverage]
public static partial class WinSCard
{
    public const uint SCARD_S_SUCCESS = 0x00000000;
    public const uint SCARD_E_TIMEOUT = 0x8010000A;
    public const uint SCARD_E_NO_SMARTCARD = 0x8010000C;
    public const uint SCARD_E_REMOVED_CARD = 0x80100069;
    public const uint SCARD_E_NO_READERS_AVAILABLE = 0x8010002E;
    public const uint SCARD_E_INSUFFICIENT_BUFFER = 0x80100018;
    public const uint SCARD_W_REMOVED_CARD = 0x80100069;
    public const uint SCARD_W_RESET_CARD = 0x80100068;

    public const uint SCARD_SCOPE_USER = 0x00000000;

    // Reader state flags (dwCurrentState / dwEventState)
    public const uint SCARD_STATE_UNAWARE = 0x00000000;
    public const uint SCARD_STATE_UNAVAILABLE = 0x00000001;
    public const uint SCARD_STATE_EMPTY = 0x00000002;
    public const uint SCARD_STATE_PRESENT = 0x00000004;
    public const uint SCARD_STATE_EXCLUSIVE = 0x00000008;
    public const uint SCARD_STATE_INUSE = 0x00000010;
    public const uint SCARD_STATE_MUTE = 0x00000020;
    public const uint SCARD_STATE_UNPOWERED = 0x00000040;
    public const uint SCARD_STATE_CHANGED = 0x00000100;

    public const uint SCARD_SHARE_SHARED = 0x00000002;
    public const uint SCARD_PROTOCOL_T0 = 0x00000001;
    public const uint SCARD_PROTOCOL_T1 = 0x00000002;
    public const uint SCARD_PROTOCOL_ANY = 0x00000003;
    public const uint SCARD_LEAVE_CARD = 0x00000000;

    /// <summary>SCARD_READERSTATE structure used by SCardGetStatusChange.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SCardReaderState
    {
        public IntPtr szReader;
        public IntPtr pvUserData;
        public uint dwCurrentState;
        public uint dwEventState;
        public uint cbAtr;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 36)]
        public byte[] atbAtr;
    }

    /// <summary>SCARD_IO_REQUEST (SCARD_PCI_T0/T1).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SCardIORequest
    {
        public uint dwProtocol;
        public uint cbPciLength;
    }

    [DllImport("winscard.dll", SetLastError = true, CharSet = CharSet.Ansi)]
    public static extern uint SCardEstablishContext(uint dwScope, IntPtr pvReserved1, IntPtr pvReserved2, out IntPtr phContext);

    [DllImport("winscard.dll", SetLastError = true, CharSet = CharSet.Ansi)]
    public static extern uint SCardReleaseContext(IntPtr hContext);

    [DllImport("winscard.dll", SetLastError = true, CharSet = CharSet.Ansi)]
    public static extern uint SCardListReadersA(IntPtr hContext, IntPtr mszGroups, IntPtr mszReaders, ref uint pcchReaders);

    [DllImport("winscard.dll", SetLastError = true, CharSet = CharSet.Ansi)]
    public static extern uint SCardGetStatusChange(IntPtr hContext, uint dwTimeout, [In, Out] SCardReaderState[] rgReaderStates, uint cReaders);

    [DllImport("winscard.dll", SetLastError = true, CharSet = CharSet.Ansi)]
    public static extern uint SCardConnect(IntPtr hContext, string szReader, uint dwShareMode, uint dwPreferredProtocols, out IntPtr phCard, out uint pdwActiveProtocol);

    [DllImport("winscard.dll", SetLastError = true, CharSet = CharSet.Ansi)]
    public static extern uint SCardDisconnect(IntPtr hCard, uint dwDisposition);

    [DllImport("winscard.dll", SetLastError = true, CharSet = CharSet.Ansi)]
    public static extern uint SCardTransmit(IntPtr hCard, IntPtr pioSendPci, byte[] pbSendBuffer, uint cbSendLength, IntPtr pioRecvPci, byte[] pbRecvBuffer, ref uint pcbRecvLength);

    [DllImport("winscard.dll", SetLastError = true, CharSet = CharSet.Ansi)]
    public static extern uint SCardControl(IntPtr hCard, uint dwControlCode, byte[] pbSendBuffer, uint cbSendLength, byte[] pbRecvBuffer, uint cbRecvLength, out uint lpBytesReturned);

    /// <summary>IOCTL_CCID_ESCAPE = SCARD_CTL_CODE(3500), used to send PC/SC escape commands.</summary>
    public const uint IOCTL_CCID_ESCAPE = 0x003136B0;

    /// <summary>Enumerates connected smart-card readers, returned as individual names.</summary>
    public static List<string> ListReaders()
    {
        IntPtr ctx = IntPtr.Zero;
        uint rc = SCardEstablishContext(SCARD_SCOPE_USER, IntPtr.Zero, IntPtr.Zero, out ctx);
        if (rc != SCARD_S_SUCCESS)
            throw new InvalidOperationException($"SCardEstablishContext failed: 0x{rc:X8}");

        try
        {
            var result = new List<string>();
            uint needed = 0;
            rc = SCardListReadersA(ctx, IntPtr.Zero, IntPtr.Zero, ref needed);
            if (rc == SCARD_E_NO_READERS_AVAILABLE || (rc == SCARD_S_SUCCESS && needed == 0))
                return result;
            if (rc != SCARD_S_SUCCESS && rc != SCARD_E_INSUFFICIENT_BUFFER)
                throw new InvalidOperationException($"SCardListReadersA (size) failed: 0x{rc:X8}");

            IntPtr buf = Marshal.AllocHGlobal((int)needed);
            try
            {
                rc = SCardListReadersA(ctx, IntPtr.Zero, buf, ref needed);
                if (rc != SCARD_S_SUCCESS)
                    throw new InvalidOperationException($"SCardListReadersA failed: 0x{rc:X8}");

                IntPtr p = buf;
                while (true)
                {
                    string name = Marshal.PtrToStringAnsi(p) ?? string.Empty;
                    if (name.Length == 0)
                        break;
                    result.Add(name);
                    p = IntPtr.Add(p, name.Length + 1);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
            return result;
        }
        finally
        {
            SCardReleaseContext(ctx);
        }
    }

    /// <summary>
    /// Reads the UID (or FeliCa IDm) of the card currently on the reader via the
    /// ACR122U "GET UID" APDU (FF CA 00 00 00). Returns the UID as uppercase hex,
    /// or <see langword="null"/> if no card is present / the read failed.
    /// </summary>
    public static string? ReadUid(string readerName) => ReadUidDetailed(readerName).Uid;

    /// <summary>
    /// Like <see cref="ReadUid"/>, but also reports <em>why</em> the read failed so the
    /// caller can surface the reason (e.g. a sharing violation when another process holds
    /// the reader exclusively).
    /// </summary>
    public static (string? Uid, string? Error) ReadUidDetailed(string readerName)
    {
        IntPtr ctx = IntPtr.Zero;
        uint rc = SCardEstablishContext(SCARD_SCOPE_USER, IntPtr.Zero, IntPtr.Zero, out ctx);
        if (rc != SCARD_S_SUCCESS)
            return (null, $"SCardEstablishContext failed: 0x{rc:X8}");

        try
        {
            rc = SCardConnect(ctx, readerName, SCARD_SHARE_SHARED, SCARD_PROTOCOL_T0 | SCARD_PROTOCOL_T1, out IntPtr hCard, out uint protocol);
            if (rc == SCARD_E_NO_SMARTCARD)
                return (null, "no card on the reader");
            if (rc != SCARD_S_SUCCESS)
                return (null, $"SCardConnect failed: 0x{rc:X8}");

            try
            {
                // APDU: FF CA 00 00 00 -> GET UID (Le = 0 = full length)
                byte[] cmd = { 0xFF, 0xCA, 0x00, 0x00, 0x00 };
                byte[] recv = new byte[260];
                uint recvLen = (uint)recv.Length;

                var pci = new SCardIORequest
                {
                    dwProtocol = (protocol & SCARD_PROTOCOL_T0) != 0 ? SCARD_PROTOCOL_T0 : SCARD_PROTOCOL_T1,
                    cbPciLength = (uint)Marshal.SizeOf<SCardIORequest>(),
                };
                IntPtr pPci = Marshal.AllocHGlobal(Marshal.SizeOf<SCardIORequest>());
                try
                {
                    Marshal.StructureToPtr(pci, pPci, false);
                    rc = SCardTransmit(hCard, pPci, cmd, (uint)cmd.Length, IntPtr.Zero, recv, ref recvLen);
                }
                finally
                {
                    Marshal.FreeHGlobal(pPci);
                }

                if (rc != SCARD_S_SUCCESS)
                    return (null, $"SCardTransmit failed: 0x{rc:X8}");
                if (recvLen < 2)
                    return (null, "no response data from the reader");

                // Strip SW1 SW2 status bytes; expect 90 00.
                uint sw = (uint)((recv[recvLen - 2] << 8) | recv[recvLen - 1]);
                if (sw != 0x9000)
                    return (null, $"GET UID rejected, SW 0x{sw:X4}");

                int uidLen = (int)recvLen - 2;
                var sb = new System.Text.StringBuilder(uidLen * 2);
                for (int i = 0; i < uidLen; i++)
                    sb.Append(recv[i].ToString("X2"));
                return (sb.ToString(), null);
            }
            finally
            {
                SCardDisconnect(hCard, SCARD_LEAVE_CARD);
            }
        }
        finally
        {
            SCardReleaseContext(ctx);
        }
    }

    /// <summary>
    /// Sets the ACR122U "buzzer output during card detection" pseudo-APDU
    /// (FF 00 52 &lt;status&gt; 00). Prefers the PC/SC escape command (works without a card,
    /// requires the CCID EscapeCommandEnable registry flag), then falls back to sending the
    /// pseudo-APDU over SCardTransmit when a card is already present.
    /// </summary>
    /// <param name="readerName">The reader name to target.</param>
    /// <param name="enabled"><see langword="true"/> to beep on card detection (default), <see langword="false"/> to mute.</param>
    /// <returns>Whether the reader accepted the command, plus a human-readable detail string.</returns>
    public static (bool ok, string message) SetCardDetectionBuzz(string readerName, bool enabled)
    {
        byte[] cmd = enabled
            ? new byte[] { 0xFF, 0x00, 0x52, 0xFF, 0x00 }
            : new byte[] { 0xFF, 0x00, 0x52, 0x00, 0x00 };

        string action = enabled ? "enable" : "mute";

        if (TryEscape(readerName, cmd, out uint escapeRc, out string escapeDetail))
        {
            return escapeRc == SCARD_S_SUCCESS
                ? (true, $"card-detection buzzer {action}d via escape command")
                : (false, $"escape command rejected ({escapeDetail})");
        }

        if (TryPseudoApdu(readerName, cmd, out string apduDetail))
            return (true, $"card-detection buzzer {action}d via APDU{apduDetail}");

        return (false, $"could not {action} the buzzer: {escapeDetail}; {apduDetail}");
    }

    private static bool TryEscape(string readerName, byte[] cmd, out uint rc, out string detail)
    {
        rc = 0;
        detail = "PC/SC escape command unavailable";
        IntPtr ctx = IntPtr.Zero;
        if (SCardEstablishContext(SCARD_SCOPE_USER, IntPtr.Zero, IntPtr.Zero, out ctx) != SCARD_S_SUCCESS)
            return false;

        try
        {
            uint crec = SCardConnect(ctx, readerName, SCARD_SHARE_SHARED, SCARD_PROTOCOL_T0 | SCARD_PROTOCOL_T1, out IntPtr hCard, out _);
            if (crec != SCARD_S_SUCCESS)
                return false;

            try
            {
                byte[] recv = new byte[260];
                rc = SCardControl(hCard, IOCTL_CCID_ESCAPE, cmd, (uint)cmd.Length, recv, (uint)recv.Length, out uint returned);
                if (rc == SCARD_S_SUCCESS && returned >= 2)
                    detail = $"SW {recv[returned - 2]:X2}{recv[returned - 1]:X2}";
                else if (rc != SCARD_S_SUCCESS)
                    detail = $"SCardControl failed (0x{rc:X8}) — PC/SC escape commands may be disabled (set EscapeCommandEnable=1 in the reader's Device Parameters registry key)";
                return rc == SCARD_S_SUCCESS;
            }
            finally
            {
                SCardDisconnect(hCard, SCARD_LEAVE_CARD);
            }
        }
        finally
        {
            SCardReleaseContext(ctx);
        }
    }

    private static bool TryPseudoApdu(string readerName, byte[] cmd, out string detail)
    {
        detail = "no card present for APDU path";
        IntPtr ctx = IntPtr.Zero;
        if (SCardEstablishContext(SCARD_SCOPE_USER, IntPtr.Zero, IntPtr.Zero, out ctx) != SCARD_S_SUCCESS)
            return false;

        try
        {
            uint crec = SCardConnect(ctx, readerName, SCARD_SHARE_SHARED, SCARD_PROTOCOL_T0 | SCARD_PROTOCOL_T1, out IntPtr hCard, out uint protocol);
            if (crec == SCARD_E_NO_SMARTCARD)
            {
                detail = "no card on the reader";
                return false;
            }
            if (crec != SCARD_S_SUCCESS)
                return false;

            try
            {
                var pci = new SCardIORequest
                {
                    dwProtocol = (protocol & SCARD_PROTOCOL_T0) != 0 ? SCARD_PROTOCOL_T0 : SCARD_PROTOCOL_T1,
                    cbPciLength = (uint)Marshal.SizeOf<SCardIORequest>(),
                };
                byte[] recv = new byte[260];
                uint recvLen = (uint)recv.Length;
                IntPtr pPci = Marshal.AllocHGlobal(Marshal.SizeOf<SCardIORequest>());
                try
                {
                    Marshal.StructureToPtr(pci, pPci, false);
                    uint rc = SCardTransmit(hCard, pPci, cmd, (uint)cmd.Length, IntPtr.Zero, recv, ref recvLen);
                    if (rc != SCARD_S_SUCCESS || recvLen < 2)
                    {
                        detail = $"APDU transmit failed (0x{rc:X8})";
                        return false;
                    }
                    uint sw = (uint)((recv[recvLen - 2] << 8) | recv[recvLen - 1]);
                    detail = $" (SW {sw:X4})";
                    return sw == 0x9000;
                }
                finally
                {
                    Marshal.FreeHGlobal(pPci);
                }
            }
            finally
            {
                SCardDisconnect(hCard, SCARD_LEAVE_CARD);
            }
        }
        finally
        {
            SCardReleaseContext(ctx);
        }
    }
}