namespace CardInBridge.Services;

/// <summary>A single card tap and its insert outcome.</summary>
public sealed class LastTap
{
    public string? Uid { get; set; }
    public string? Name { get; set; }
    public string? Code { get; set; }
    public bool Ok { get; set; }
    public string? Message { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Live bridge state surfaced to the TUI dashboard. Written by
/// <see cref="BridgeSession"/> and read (snapshot-style) by the renderer.
/// </summary>
public sealed class BridgeStatus
{
    private LastTap[] _recentTaps = Array.Empty<LastTap>();

    public string? ApiEndPoint { get; set; }
    public bool ApiConnected { get; set; }
    public string? ApiError { get; set; }
    public string? LauncherVersion { get; set; }
    public string? Reader { get; set; }
    public bool BuzzerMuted { get; set; }
    public int Player { get; set; }
    public int MappingCount { get; set; }
    public string? DefaultCode { get; set; }
    public int TapCount { get; set; }
    public DateTime StartedAt { get; } = DateTime.UtcNow;
    public bool Running { get; set; } = true;
    public LastTap? LastTap { get; private set; }

    /// <summary>Recent taps, most recent first (max 4). Reference is swapped atomically.</summary>
    public IReadOnlyList<LastTap> RecentTaps => _recentTaps;

    public void PushTap(string? uid, string? name, string? code, bool ok, string? message)
    {
        var tap = new LastTap
        {
            Uid = uid,
            Name = name,
            Code = code,
            Ok = ok,
            Message = message,
        };

        var next = new LastTap[Math.Min(_recentTaps.Length + 1, 4)];
        next[0] = tap;
        Array.Copy(_recentTaps, 0, next, 1, next.Length - 1);
        _recentTaps = next;

        LastTap = tap;
        TapCount++;
    }
}
