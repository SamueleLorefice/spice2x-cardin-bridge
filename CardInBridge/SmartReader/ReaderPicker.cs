namespace CardInBridge.SmartReader;

/// <summary>Selects a reader to use, preferring an explicit config value or an ACR122U.</summary>
public static class ReaderPicker
{
    /// <summary>Test seam: the source of the live reader list.</summary>
    internal static Func<List<string>> ListReadersSource = WinSCard.ListReaders;

    /// <summary>Test seam: reads a card UID from a reader.</summary>
    internal static Func<string, string?> ReadUidSource = WinSCard.ReadUid;

    /// <summary>
    /// Returns the reader most appropriate for the bridge: the configured one if it
    /// matches a live reader, otherwise the first ACR122U, otherwise the only reader.
    /// </summary>
    public static string? Pick(string? configured)
    {
        var readers = ListReadersSource();
        if (readers.Count == 0)
            return null;

        if (!string.IsNullOrWhiteSpace(configured))
        {
            var exact = readers.FirstOrDefault(r => string.Equals(r, configured, StringComparison.OrdinalIgnoreCase));
            if (exact is not null)
                return exact;
        }

        var acr = readers.FirstOrDefault(r => r.Contains("ACR122", StringComparison.OrdinalIgnoreCase));
        if (acr is not null)
            return acr;

        return readers.Count == 1 ? readers[0] : null;
    }

    /// <summary>Waits up to <paramref name="seconds"/> for a card to appear and returns its UID.</summary>
    public static string? WaitForCard(string reader, int seconds, Action? heartbeat = null)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < deadline)
        {
            string? uid = ReadUidSource(reader);
            if (uid is not null)
                return uid;
            heartbeat?.Invoke();
            Thread.Sleep(250);
        }
        return null;
    }
}