using System.Buffers.Binary;
using System.Collections.Concurrent;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace OctoglowSender;

// One loopback capture, independent senders and accounts for every Light Duo.
// No dependency on DeskClockSession or its notification rules.
internal static partial class LightDuoRuntime
{
    private static CancellationTokenSource? _stop;
    private static LightDuoSavedDevice[] _devices = [];
    private static readonly ConcurrentDictionary<string, string> Status = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> NotificationGates = new(StringComparer.Ordinal);
    internal static readonly ConcurrentDictionary<string, string> NotificationApps = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object AudioGate = new();
    private static readonly float[] Left = new float[512], Right = new float[512];
    private static int _write, _samples, _sampleRate = 48000;
    private static long _lastAudio;
    internal static double AudioLevel { get; private set; }
    internal static string AudioStatus(string id) => Status.GetValueOrDefault(id, AppStrings.IsEnglish ? "Ready" : "Pregătit");
    internal static DeviceDescriptor Describe(LightDuoSavedDevice d) => new(d.Id, DeviceKind.LightDuo, "Octoglow Light Duo", d.Address, true, d.Address, d.Port);
    internal static void Start()
    {
        if (_stop is not null) return;
        ConfigStore.Update(_=>{}); // Drop retired integration fields on the next serialized configuration.
        _stop = new(); var token = _stop.Token;
        _ = Task.Run(() => CaptureLoop(token));
        _ = Task.Run(() => DuoPcMedia.Run(()=>Plans.Values.Any(c=>c.On("nowplaying")),token));
        _ = Task.Run(() => DuoPcInput.Run(()=>Plans.Values.Any(c=>c.On("input")||(c.On("monitor")&&c.Number("monitorMod")==2)),token));
        _ = Task.Run(() => NotificationLoop(token));
        _ = Task.Run(() => Reconcile(token));
    }
    internal static void DisconnectDevice(string id){Plans.TryRemove(id,out _);MonitorPreviews.TryRemove(id,out _);Status.TryRemove(id,out _);Volatile.Write(ref _devices,Volatile.Read(ref _devices).Where(d=>d.Id!=id).ToArray());}
    internal static void Stop() { _stop?.Cancel(); _stop = null; }
    private static async Task Reconcile(CancellationToken token)
    {
        var workers = new Dictionary<string, Task>();
        try
        {
            while (!token.IsCancellationRequested)
            {
                Volatile.Write(ref _devices, ConfigStore.Load().LightDuoDevices.Where(d=>!d.Disconnected).ToArray());
                foreach (var device in _devices)
                    if (!workers.TryGetValue(device.Id, out var worker) || worker.IsCompleted)
                        workers[device.Id] = Task.Run(() => TelemetrySender(device.Id, token), token);
                await Task.Delay(750, token);
            }
        }
        catch (OperationCanceledException) { }
    }
    private static async Task CaptureLoop(CancellationToken token)
    {
        AudioCapture? capture = null; string endpoint = "";
        try
        {
            while (!token.IsCancellationRequested)
            {
                bool needed = Plans.Values.Any(c=>c.On("nowplaying")||(c.On("monitor")&&c.Number("monitorMod")==1));
                var current = needed ? AudioCapture.DefaultOutputKey() : "";
                if (!needed || capture?.IsCapturing != true || current != endpoint)
                {
                    capture?.Dispose(); capture = null;
                    lock (AudioGate) { _lastAudio = 0; _samples = _write = 0; Array.Clear(Left); Array.Clear(Right); }
                    AudioLevel = 0;
                    if (needed)
                    {
                        capture = AudioCapture.StartDefaultOutput(); endpoint = current;
                        if (capture is not null)
                        {
                            var format = capture.Format; _sampleRate = format.SampleRate;
                            capture.DataAvailable += (bytes, count) => Samples(bytes, count, format);
                        }
                    }
                }
                await Task.Delay(1000, token);
            }
        }
        catch (OperationCanceledException) { }
        finally { capture?.Dispose(); AudioLevel = 0; }
    }
    internal static float Sample(ReadOnlySpan<byte> bytes, AudioCapture.CaptureFormat f)
    {
        float sample = f.IsFloat && f.BitsPerSample == 32 ? BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes))
            : f.BitsPerSample == 16 ? BinaryPrimitives.ReadInt16LittleEndian(bytes) / 32768f
            : f.BitsPerSample == 24 ? ((bytes[0] | bytes[1] << 8 | bytes[2] << 16) << 8 >> 8) / 8388608f
            : f.BitsPerSample == 32 ? BinaryPrimitives.ReadInt32LittleEndian(bytes) / 2147483648f : 0;
        return float.IsFinite(sample) ? Math.Clamp(sample, -1, 1) : 0;
    }
    private static void Samples(byte[] bytes, int count, AudioCapture.CaptureFormat format)
    {
        if (format.Channels < 1 || format.BlockAlign < 1) return;
        lock (AudioGate)
        {
            for (int at = 0; at + format.BlockAlign <= count; at += format.BlockAlign)
            {
                Left[_write] = Sample(bytes.AsSpan(at), format);
                Right[_write] = format.Channels > 1 ? Sample(bytes.AsSpan(at + format.BitsPerSample / 8), format) : Left[_write];
                _write = (_write + 1) % 512; _samples = Math.Min(512, _samples + 1);
            }
            _lastAudio = Environment.TickCount64;
        }
    }
    private static (float Rms, byte[] Bands) Analyze()
    {
        var l = new float[512]; var r = new float[512];
        lock (AudioGate)
        {
            if (_samples < 512 || Environment.TickCount64 - _lastAudio > 250) return (0, new byte[96]);
            for (int i = 0; i < 512; i++) { l[i] = Left[(_write + i) % 512]; r[i] = Right[(_write + i) % 512]; }
        }
        float sum = 0; for (int i = 0; i < 512; i++) sum += (l[i] * l[i] + r[i] * r[i]) * .5f;
        var rms = MathF.Sqrt(sum / 512); AudioLevel = Math.Clamp(rms * 300, 0, 100);
        return (rms, CloudAudioAnalysis.Build(l, r, _sampleRate));
    }
    internal static (string Color, int Level) AudioFrame(float rms, byte[] bands, LightDuoIntegrationSettings settings, double seconds, ref double smoothed,DuoTuning? tuning=null)
    {
        var target = Math.Clamp((rms < .0008 ? 0 : Math.Sqrt(rms) * 2.4) * Math.Clamp(settings.Sensitivity, 10, 300) / 100, 0, 1);
        double release = .12 + (100 - Math.Clamp(settings.Smoothing, 0, 100)) / 130.0;
        smoothed += (target - smoothed) * (target > smoothed ? .72 : release);
        if (smoothed < .005) smoothed = 0;
        string color = settings.AudioColor;
        if (settings.AudioMode == "rainbow") color = Hue(seconds / 12 % 1);
        else if (settings.AudioMode == "spectrum")
        {
            var low = bands.Take(5).Concat(bands.Skip(16).Take(5)).DefaultIfEmpty().Max();
            var mid = bands.Skip(5).Take(6).Concat(bands.Skip(21).Take(6)).DefaultIfEmpty().Max();
            var high = bands.Skip(11).Take(5).Concat(bands.Skip(27).Take(5)).DefaultIfEmpty().Max();
            double max = Math.Max(1, (int)Math.Max(low, Math.Max(mid, high)));
            color = DuoTelemetryMath.Hex(DuoAppearance.Spectrum(low,mid,high,tuning??new()));
        }
        return (color, (int)Math.Round(smoothed * 100));
    }
    private static string Hue(double h)
    {
        double x = 1 - Math.Abs(h * 6 % 2 - 1);
        var (r, g, b) = (int)(h * 6) switch { 0 => (1d, x, 0d), 1 => (x, 1d, 0d), 2 => (0d, 1d, x), 3 => (0d, x, 1d), 4 => (x, 0d, 1d), _ => (1d, 0d, x) };
        return $"#{(int)(r * 255):X2}{(int)(g * 255):X2}{(int)(b * 255):X2}";
    }
    internal static async Task<bool> RequestNotificationsAsync() =>
        await UserNotificationListener.Current.RequestAccessAsync() == UserNotificationListenerAccessStatus.Allowed;
    private static async Task NotificationLoop(CancellationToken token)
    {
        HashSet<uint>? seen = null; var lastSent = new Dictionary<string, long>(); string errorText = "";
        try
        {
            while (!token.IsCancellationRequested)
            {
                var devices = Volatile.Read(ref _devices).Where(d => d.Integrations?.Notifications == true&&Plans.TryGetValue(d.Id,out var plan)&&plan.On("notifications")).ToArray();
                if (devices.Length == 0) { seen = null; await Task.Delay(500, token); continue; }
                try
                {
                    var listener = UserNotificationListener.Current;
                    if (listener.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed)
                        throw new InvalidOperationException(AppStrings.IsEnglish ? "Windows notification access is disabled. Enable access in Integrations > Notifications." : "Accesul la notificările Windows este oprit. Activează-l în Integrări > Notificări.");
                    var notifications = await listener.GetNotificationsAsync(NotificationKinds.Toast);
                    var current = notifications.Select(n => n.Id).ToHashSet();
                    foreach (var n in notifications)
                    {
                        var appId = n.AppInfo?.AppUserModelId ?? ""; var name = n.AppInfo?.DisplayInfo?.DisplayName ?? appId;
                        if (appId.Length > 0) NotificationApps[appId] = name;
                        if (seen is null || seen.Contains(n.Id) || DateTimeOffset.UtcNow - n.CreationTime > TimeSpan.FromSeconds(10)) continue;
                        foreach (var d in devices)
                        {
                            if (d.Integrations.MutedApps.Contains(appId, StringComparer.OrdinalIgnoreCase) || Environment.TickCount64 - lastSent.GetValueOrDefault(d.Id) < 700) continue;
                            lastSent[d.Id] = Environment.TickCount64;
                            // Dispatch per-device so an offline Light Duo cannot block another.
                            _ = DeliverNotificationAsync(d, appId, name, token);
                        }
                    }
                    seen = current; errorText = "";
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    if (errorText != error.Message)
                        foreach (var d in devices) AppLog.WriteLightDuo(d.Id, "[NOTIFICATION ERR] " + error.Message);
                    errorText = error.Message;
                }
                await Task.Delay(350, token);
            }
        }
        catch (OperationCanceledException) { }
    }
    internal static async Task<bool> DeliverNotificationAsync(LightDuoSavedDevice d, string appId, string app, CancellationToken token)
    {
        if (d.Integrations?.Notifications != true || d.Integrations.MutedApps.Contains(appId, StringComparer.OrdinalIgnoreCase)) return false;
        var gate = NotificationGates.GetOrAdd(d.Id, _ => new(1,1));
        if (!await gate.WaitAsync(0, token)) return false;
        try
        {
            var json = await LightDuoDeviceApi.PostAsync(Describe(d), "/led/notify", new Dictionary<string,string>{{"category",Array.IndexOf(DuoNotificationProfile.Keys,DuoNotificationCategory.For(appId,app,d.Integrations.NotificationCategories)).ToString(System.Globalization.CultureInfo.InvariantCulture)}}, token);
            var suppressed = System.Text.Json.Nodes.JsonNode.Parse(json)?["suppressed"]?.GetValue<bool>() == true;
            if (!suppressed) AppLog.WriteLightDuo(d.Id, "[NOTIFICATION] " + app);
            return !suppressed;
        }
        catch (OperationCanceledException) { }
        catch (Exception error) { AppLog.WriteLightDuo(d.Id, "[NOTIFICATION ERR] " + error.Message); }
        finally { gate.Release(); }
        return false;
    }
}
