using System.Runtime.InteropServices;

namespace CardInBridge.SmartReader;

/// <summary>Thin P/Invoke wrapper around winscard.dll (Windows Smart Card / PC/SC).</summary>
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
    public static string? ReadUid(string readerName)
    {
        IntPtr ctx = IntPtr.Zero;
        uint rc = SCardEstablishContext(SCARD_SCOPE_USER, IntPtr.Zero, IntPtr.Zero, out ctx);
        if (rc != SCARD_S_SUCCESS)
            return null;

        try
        {
            rc = SCardConnect(ctx, readerName, SCARD_SHARE_SHARED, SCARD_PROTOCOL_T0 | SCARD_PROTOCOL_T1, out IntPtr hCard, out uint protocol);
            if (rc == SCARD_E_NO_SMARTCARD || rc != SCARD_S_SUCCESS)
                return null;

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
                    return null;
                if (recvLen < 2)
                    return null;

                // Strip SW1 SW2 status bytes; expect 90 00.
                uint sw = (uint)((recv[recvLen - 2] << 8) | recv[recvLen - 1]);
                if (sw != 0x9000)
                    return null;

                int uidLen = (int)recvLen - 2;
                var sb = new System.Text.StringBuilder(uidLen * 2);
                for (int i = 0; i < uidLen; i++)
                    sb.Append(recv[i].ToString("X2"));
                return sb.ToString();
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