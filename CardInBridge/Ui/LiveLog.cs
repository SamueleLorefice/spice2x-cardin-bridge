namespace CardInBridge.Ui;

/// <summary>Thread-safe buffer of the most recent log lines for live rendering.</summary>
public sealed class LiveLog
{
    private readonly int _capacity;
    private readonly List<string> _lines = new();
    private readonly List<DateTime> _times = new();
    private readonly object _gate = new();

    public LiveLog(int capacity) => _capacity = capacity;

    public void Add(string line)
    {
        lock (_gate)
        {
            _lines.Add(line);
            _times.Add(DateTime.Now);
            if (_lines.Count > _capacity)
            {
                _lines.RemoveAt(0);
                _times.RemoveAt(0);
            }
        }
    }

    /// <summary>Returns a snapshot of the current lines (most recent last).</summary>
    public string[] Snapshot()
    {
        lock (_gate)
            return _lines.ToArray();
    }

    /// <summary>Returns a snapshot of the current lines with the local time each was recorded.</summary>
    public (DateTime At, string Line)[] SnapshotWithTime()
    {
        lock (_gate)
        {
            var result = new (DateTime, string)[_lines.Count];
            for (int i = 0; i < _lines.Count; i++)
                result[i] = (_times[i], _lines[i]);
            return result;
        }
    }
}