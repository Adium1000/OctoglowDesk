using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace OctoglowSender;

// Every option here belongs to one physical Light Duo. Clock settings are never read.
public sealed class LightDuoIntegrationSettings
{
    public int TelemetryVersion { get; set; }
    public int MonitorSource { get; set; }
    public bool MonitorSourceMigrated { get; set; }
    public Dictionary<string,string> NotificationCategories { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool InputOnlyApps { get; set; }
    public bool InputForegroundOnly { get; set; } = true;
    public List<string> InputApps { get; set; } = [];

    public bool Notifications { get; set; }
    public List<string> MutedApps { get; set; } = [];
    public bool Audio { get; set; }
    public string AudioTarget { get; set; } = "both";
    public string AudioMode { get; set; } = "spectrum";
    public string AudioColor { get; set; } = "#00BFFF";
    public int Sensitivity { get; set; } = 100;
    public int Smoothing { get; set; } = 65;
}

internal static class LightDuoSettings
{
    private static readonly object SnapshotGate = new();
    private static List<LightDuoSavedDevice>? _snapshot;
    private static long _snapshotAt;
    internal static LightDuoSavedDevice? Find(string id)
    {
        lock (SnapshotGate)
        {
            if (_snapshot is null || Environment.TickCount64 - _snapshotAt >= 500)
            {
                _snapshot = ConfigStore.Load().LightDuoDevices; _snapshotAt = Environment.TickCount64;
            }
            return _snapshot.FirstOrDefault(d => d.Id == id);
        }
    }
    internal static void ForgetCache(){lock(SnapshotGate)_snapshot=null;}
    internal static void Update(string id, Action<LightDuoSavedDevice> change)
    {
        ConfigStore.Update(c => { var saved = c.LightDuoDevices.FirstOrDefault(d => d.Id == id); if (saved is not null) change(saved); });
        lock (SnapshotGate) _snapshot = null;
    }
    internal static string Protect(string text) => string.IsNullOrEmpty(text) ? "" : Convert.ToBase64String(
        ProtectedData.Protect(Encoding.UTF8.GetBytes(text), null, DataProtectionScope.CurrentUser));
    internal static string Unprotect(string text)
    {
        try { return string.IsNullOrEmpty(text) ? "" : Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(text), null, DataProtectionScope.CurrentUser)); }
        catch (CryptographicException) { return ""; }
        catch (FormatException) { return ""; }
    }
}

internal sealed class DuoStrip
{
    internal bool Enabled, FadeOff, AutoDim;
    internal string Effect = "solid", SolidColor = "#FFFFFF";
    internal int Brightness = 80, Speed = 35, NightBrightness = 10, DimFrom = 1320, DimTo = 420;
    internal List<string> FadeColors = ["#FF0000"], FlashColors = ["#FF0000"];
    internal static DuoStrip Read(JsonNode? n) => new()
    {
        Enabled = n?["enabled"]?.GetValue<bool>() ?? false, Effect = n?["effect"]?.GetValue<string>() ?? "solid",
        Brightness = n?["brightness"]?.GetValue<int>() ?? 80, Speed = n?["speed"]?.GetValue<int>() ?? 35,
        FadeOff = n?["fadeOff"]?.GetValue<bool>() ?? false, AutoDim = n?["autoDim"]?.GetValue<bool>() ?? false,
        NightBrightness = n?["nightBrightness"]?.GetValue<int>() ?? 10, DimFrom = n?["dimFrom"]?.GetValue<int>() ?? 1320, DimTo = n?["dimTo"]?.GetValue<int>() ?? 420,
        SolidColor = n?["solidColor"]?.GetValue<string>() ?? "#FFFFFF",
        FadeColors = Colors(n?["fadeColors"] ?? n?["colors"]), FlashColors = Colors(n?["flashColors"] ?? n?["colors"]),
    };
    private static List<string> Colors(JsonNode? n) => n is JsonArray a && a.Count > 0 ? a.Select(c => c!.GetValue<string>()).Take(10).ToList() : ["#FF0000"];
    internal DuoStrip Clone() => new() { Enabled = Enabled, Effect = Effect, SolidColor = SolidColor, Brightness = Brightness, Speed = Speed,
        FadeOff = FadeOff, AutoDim = AutoDim, NightBrightness = NightBrightness, DimFrom = DimFrom, DimTo = DimTo,
        FadeColors = [.. FadeColors], FlashColors = [.. FlashColors] };
}

internal sealed class DuoLeds
{
    internal bool Sync, NotifyEnabled = true;
    internal DuoStrip[] Strips = [new(), new()];
    internal string[] Names = ["", ""];
    internal int[] Icons = [0, 0];
    internal string NotifyTarget = "both", NotifyColor = "#FFB4AB";
    internal int FadeIn = 300, Hold = 700, FadeOut = 600;
    internal static DuoLeds Read(string json)
    {
        var n = JsonNode.Parse(json)!; var notify = n["notification"];
        var r = new DuoLeds { Sync = n["sync"]?.GetValue<bool>() ?? false, Strips = [DuoStrip.Read(n["a"]), DuoStrip.Read(n["b"])],
            NotifyEnabled = notify?["enabled"]?.GetValue<bool>() ?? true, NotifyTarget = notify?["target"]?.GetValue<string>() ?? "both",
            NotifyColor = notify?["color"]?.GetValue<string>() ?? "#FFB4AB", FadeIn = notify?["fadeIn"]?.GetValue<int>() ?? 300,
            Hold = notify?["hold"]?.GetValue<int>() ?? 700, FadeOut = notify?["fadeOut"]?.GetValue<int>() ?? 600 };
        for (int i = 0; i < 2; i++) { r.Names[i] = n["identity"]?[i]?["name"]?.GetValue<string>() ?? ""; r.Icons[i] = n["identity"]?[i]?["icon"]?.GetValue<int>() ?? 0; }
        return r;
    }
    internal IEnumerable<KeyValuePair<string, string>> Form(bool commit)
    {
        var f = new Dictionary<string, string> { ["sync"] = Sync ? "1" : "0", ["commit"] = commit ? "1" : "0",
            ["notify_enabled"] = NotifyEnabled ? "1" : "0", ["notify_target"] = NotifyTarget, ["notify_color"] = NotifyColor,
            ["notify_fadeIn"] = FadeIn.ToString(), ["notify_hold"] = Hold.ToString(), ["notify_fadeOut"] = FadeOut.ToString() };
        for (int i = 0; i < 2; i++)
        {
            var s = Strips[Sync ? 0 : i]; var p = i == 0 ? "a_" : "b_";
            f[p + "enabled"] = s.Enabled ? "1" : "0"; f[p + "effect"] = s.Effect;
            f[p + "brightness"] = s.Brightness.ToString(); f[p + "speed"] = s.Speed.ToString(); f[p + "solidColor"] = s.SolidColor;
            f[p + "fadeOff"] = s.FadeOff ? "1" : "0"; f[p + "autoDim"] = s.AutoDim ? "1" : "0";
            f[p + "nightBrightness"] = s.NightBrightness.ToString(); f[p + "dimFrom"] = s.DimFrom.ToString(); f[p + "dimTo"] = s.DimTo.ToString();
            f[p + "fadeCount"] = s.FadeColors.Count.ToString(); f[p + "flashCount"] = s.FlashColors.Count.ToString();
            for (int k = 0; k < s.FadeColors.Count; k++) f[p + "f" + k] = s.FadeColors[k];
            for (int k = 0; k < s.FlashColors.Count; k++) f[p + "x" + k] = s.FlashColors[k];
        }
        return f;
    }
}
