namespace OctoglowSender;

// Telemetry is shown only while the actual game window is in the foreground.
internal static partial class ForegroundGame
{
    private static readonly object Sync = new();
    private static DateTime _nextRead = DateTime.MinValue;
    private static string _name = "";

    internal static Func<string> ReadName = ReadForegroundName;

    internal static bool IsBeamNgFocused() =>
        IsFocused("BeamNG.drive.x64") || IsFocused("BeamNG.drive.x64.ui") ||
        IsFocused("BeamNG.drive.arm64") || IsFocused("BeamNG.drive.arm64.ui");

    internal static bool IsFocused(string processName)
    {
        lock (Sync)
        {
            var now = DateTime.UtcNow;
            if (now >= _nextRead)
            {
                try { _name = ReadName(); }
                catch { _name = ""; }
                _nextRead = now.AddMilliseconds(120);
            }
            return string.Equals(_name, processName, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static string ReadForegroundName()
    {
        var window = GetForegroundWindow();
        if (window == 0 || GetWindowThreadProcessId(window, out var pid) == 0 || pid == 0) return "";
        return Path.GetFileNameWithoutExtension(ImagePath(pid)) ?? "";
    }
}
