using System.IO;
using System.Text.Json;

namespace OctoglowSender;

internal sealed record NotificationAppRule(string Id, string Name, string Category, bool Enabled);

// Windows application identities and their classifications are local to this PC.
// Copy-on-write snapshots let the listener read without racing the settings UI.
internal static class NotificationRules
{
    private static readonly object Gate = new();
    private static NotificationAppRule[]? _rules;
    private static string FilePath => Path.Combine(Path.GetDirectoryName(ConfigStore.FilePath)!, "notification-rules.json");
    private static bool CategoryValid(string value) => value is "other" or "social" or "games" or "system";

    private static NotificationAppRule[]? ReadFile(string path)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(path));
            if (document.RootElement.ValueKind != JsonValueKind.Array) return null;
            string Read(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
            return document.RootElement.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object)
                .Select(e => new NotificationAppRule(Read(e, "id"), Read(e, "name"), Read(e, "category"),
                    !e.TryGetProperty("enabled", out var v) || v.ValueKind != JsonValueKind.False))
                .Where(r => !string.IsNullOrWhiteSpace(r.Id) && r.Id.Length <= 512 && !string.IsNullOrWhiteSpace(r.Name) && r.Name.Length <= 128)
                .Select(r => r with { Category = CategoryValid(r.Category) ? r.Category : "other" })
                .GroupBy(r => r.Id, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).Take(300).ToArray();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static NotificationAppRule[] ReadLocked() => _rules ??= ReadFile(FilePath) ?? ReadFile(FilePath + ".bak") ?? [];

    private static void WriteLocked(NotificationAppRule[] updated)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temp = FilePath + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new Utf8JsonWriter(stream))
            {
                writer.WriteStartArray();
                foreach (var rule in updated)
                {
                    writer.WriteStartObject(); writer.WriteString("id", rule.Id); writer.WriteString("name", rule.Name);
                    writer.WriteString("category", rule.Category); writer.WriteBoolean("enabled", rule.Enabled); writer.WriteEndObject();
                }
                writer.WriteEndArray(); writer.Flush(); stream.Flush(true);
            }
            if (ReadFile(FilePath) is not null) File.Copy(FilePath, FilePath + ".bak", overwrite: true);
            File.Move(temp, FilePath, overwrite: true);
            _rules = updated;
        }
        finally { try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }

    internal static IReadOnlyList<NotificationAppRule> Snapshot()
    {
        lock (Gate) return ReadLocked().ToArray();
    }

    internal static NotificationAppRule Resolve(string id, string name)
    {
        id = (id ?? "").Trim(); name = (name ?? "").Trim();
        if (name.Length == 0) name = "Windows";
        if (name.Length > 128) name = name[..128];
        if (id.Length == 0 || id.Length > 512) id = "name:" + name;
        lock (Gate)
        {
            var rules = ReadLocked();
            var found = rules.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase))
                ?? rules.FirstOrDefault(r => r.Id.StartsWith("name:", StringComparison.OrdinalIgnoreCase) && string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
            if (found is not null) return found;
            var created = new NotificationAppRule(id, name, "other", true);
            if (rules.Length >= 300) return created;
            try { WriteLocked([.. rules, created]); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            return created;
        }
    }

    internal static void Set(NotificationAppRule rule)
    {
        if (string.IsNullOrWhiteSpace(rule.Id) || rule.Id.Length > 512 || string.IsNullOrWhiteSpace(rule.Name) ||
            rule.Name.Length > 128 || !CategoryValid(rule.Category)) throw new ArgumentException("Invalid notification rule");
        lock (Gate)
        {
            var rules = ReadLocked().ToList();
            var index = rules.FindIndex(r => string.Equals(r.Id, rule.Id, StringComparison.OrdinalIgnoreCase));
            if (index >= 0) rules[index] = rule;
            else if (rules.Count < 300) rules.Add(rule);
            else throw new InvalidOperationException("Too many notification applications");
            WriteLocked(rules.ToArray());
        }
    }
}
