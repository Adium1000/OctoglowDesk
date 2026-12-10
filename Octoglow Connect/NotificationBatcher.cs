namespace OctoglowSender;

internal sealed class NotificationBatch
{
    public required string App;
    public required string Id;
    public required string Text;
    public required DateTime FirstUtc;
    public DateTime LastUtc;
    public int Count;
}

// A short quiet period groups bursts from the same app. The maximum wait keeps
// a busy app from delaying a batch forever; different apps never share one.
internal sealed class NotificationBatcher
{
    private readonly Dictionary<string, NotificationBatch> _batches = new(StringComparer.OrdinalIgnoreCase);

    internal void Add(string id, string app, string text, DateTime now)
    {
        if (_batches.TryGetValue(id, out var batch)) { batch.Count++; batch.LastUtc = now; }
        else _batches[id] = new NotificationBatch { Id = id, App = app, Text = text, Count = 1, FirstUtc = now, LastUtc = now };
    }

    internal NotificationBatch[] TakeReady(DateTime now, bool flushAll)
    {
        var ready = _batches.Values.Where(b => flushAll || (now - b.LastUtc).TotalMilliseconds >= 900 ||
            (now - b.FirstUtc).TotalMilliseconds >= 2500).OrderBy(b => b.FirstUtc).ToArray();
        foreach (var batch in ready) _batches.Remove(batch.Id);
        return ready;
    }
}
