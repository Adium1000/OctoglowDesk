using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace OctoglowSender.Devices.Macro.Services;

internal sealed record MacroInstalledApp(string Name, string Target, string Icon, bool IsShellApp);

internal static class MacroInstalledApps
{
    private static Task<IReadOnlyList<MacroInstalledApp>>? _cached;
    internal static Task<IReadOnlyList<MacroInstalledApp>> LoadAsync() => _cached ??= LoadCoreAsync();

    private static async Task<IReadOnlyList<MacroInstalledApp>> LoadCoreAsync()
    {
        // Shell automation lives in an isolated STA process, keeping COM reflection
        // out of the Native AOT app and shell extensions away from its UI thread.
        var script = Path.Combine(AppContext.BaseDirectory, "Assets", "macro-apps.ps1");
        var start = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell", "v1.0", "powershell.exe"))
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
            RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 };
        start.ArgumentList.Add("-NoProfile"); start.ArgumentList.Add("-NonInteractive"); start.ArgumentList.Add("-STA");
        // Fixed, packaged code only; no user path or app name is interpolated.
        start.ArgumentList.Add("-EncodedCommand");
        start.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(await File.ReadAllTextAsync(script))));
        using var process = Process.Start(start) ?? throw new IOException("Could not read the Windows application list.");
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        try { await process.WaitForExitAsync(deadline.Token); }
        catch { try { process.Kill(true); } catch { } _cached = null; throw; }
        var text = await output; var error = await errors;
        if (process.ExitCode != 0) { _cached = null; throw new IOException("Windows application catalog: " + error); }
        using var json = JsonDocument.Parse(text);
        var items = new List<MacroInstalledApp>();
        foreach (var item in json.RootElement.EnumerateArray())
        {
            var name = item.GetProperty("Name").GetString() ?? "";
            var target = item.GetProperty("Target").GetString() ?? "";
            var shell = !Path.IsPathFullyQualified(target);
            if (name.Length == 0 || (shell && !MacroHostStore.ValidShellApp(target)) ||
                (!shell && !new[] { ".exe", ".lnk" }.Contains(Path.GetExtension(target), StringComparer.OrdinalIgnoreCase))) continue;
            items.Add(new(name, target, item.GetProperty("Icon").GetString() ?? "", shell));
        }
        return items.DistinctBy(a => a.Target, StringComparer.OrdinalIgnoreCase).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
}
