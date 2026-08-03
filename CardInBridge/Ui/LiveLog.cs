namespace CardInBridge.Ui;

/// <summary>Thread-safe buffer of the most recent log lines for live rendering.</summary>
public sealed class LiveLog
{
    private readonly int _capacity;
    private readonly List<string> _lines = new();
    private readonly object _gate = new();

    public LiveLog(int capacity) => _capacity = capacity;

    public void Add(string line)
    {
        lock (_gate)
        {
            _lines.Add(line);
            if (_lines.Count > _capacity)
                _lines.RemoveAt(0);
        }
    }

    /// <summary>Returns a snapshot of the current lines (most recent last).</summary>
    public string[] Snapshot()
    {
        lock (_gate)
            return _lines.ToArray();
    }
}