namespace OctoglowSender.Devices.Macro.Services;

internal sealed record MacroConnectionSnapshot(string Id, string? Port, bool Present, bool IsConnected);

// One serial session per physical USB container. Pages keep their service
// reference while the COM number can change after reconnecting a board.
internal static class MacroSerialBus
{
    private sealed class Entry(MacroSerialService service)
    {
        internal MacroSerialService Service { get; } = service;
        internal bool Present;
        internal string? Port;
    }

    private static readonly object Gate = new();
    private static readonly Dictionary<string, Entry> Entries = new(StringComparer.OrdinalIgnoreCase);
    private static CancellationTokenSource? _stop;
    private static Task? _worker;
    internal static event Action? DevicesChanged;

    internal static IReadOnlyList<MacroConnectionSnapshot> Devices
    {
        get
        {
            lock (Gate)
                return Entries.Select(pair => new MacroConnectionSnapshot(pair.Key, pair.Value.Port,
                    pair.Value.Present, pair.Value.Service.IsConnected))
                    .OrderBy(device => device.Id, StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }

    internal static int PresentCount
    {
        get { lock (Gate) return Entries.Count(pair => pair.Key.StartsWith("macro:", StringComparison.OrdinalIgnoreCase) && pair.Value.Present); }
    }

    internal static bool IsPresent(string id)
    {
        lock (Gate) return Entries.TryGetValue(id, out var entry) && entry.Present;
    }

    internal static MacroSerialService Get(string id)
    {
        lock (Gate)
        {
            if (Entries.TryGetValue(id, out var entry)) return entry.Service;
            var service = new MacroSerialService(id, null);
            service.ConnectionChanged += _ => DevicesChanged?.Invoke();
            entry = new Entry(service);
            Entries.Add(id, entry);
            if (_worker is not null) service.Start();
            return service;
        }
    }

    internal static void Start()
    {
        lock (Gate)
        {
            if (_worker is not null) return;
            var stop = new CancellationTokenSource();
            _stop = stop;
            _worker = Task.Run(() => PollAsync(stop.Token));
        }
    }

    private static async Task PollAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                var found = MacroPortDiscovery.FindDevices();
                var ids = found.Select(device => device.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var changed = false;
                foreach (var device in found)
                {
                    var service = Get(device.Id);
                    lock (Gate)
                    {
                        var entry = Entries[device.Id];
                        if (!entry.Present || !string.Equals(entry.Port, device.Port, StringComparison.OrdinalIgnoreCase))
                            changed = true;
                        entry.Present = true;
                        entry.Port = device.Port;
                    }
                    service.SetTargetPort(device.Port);
                }
                lock (Gate)
                {
                    foreach (var (id, entry) in Entries)
                    {
                        if (ids.Contains(id) || !entry.Present) continue;
                        entry.Present = false;
                        entry.Port = null;
                        entry.Service.SetTargetPort(null);
                        changed = true;
                    }
                }
                if (changed) DevicesChanged?.Invoke();
            }
            catch (Exception error)
            {
                AppLog.Write($"[MACRO DISCOVERY] {error.Message}");
            }
            try { await Task.Delay(1500, token); }
            catch (OperationCanceledException) { break; }
        }
    }

    internal static void Dispose()
    {
        CancellationTokenSource? stop;
        Task? worker;
        MacroSerialService[] services;
        lock (Gate)
        {
            stop = _stop;
            worker = _worker;
            services = Entries.Values.Select(entry => entry.Service).ToArray();
            _stop = null;
            _worker = null;
            Entries.Clear();
        }
        stop?.Cancel();
        try { worker?.Wait(TimeSpan.FromSeconds(2)); } catch (Exception) { }
        foreach (var service in services) service.Dispose();
        stop?.Dispose();
    }
}
