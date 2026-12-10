using System.Text.Json;

namespace OctoglowSender;

internal readonly record struct DuoAuthState(string Id, string Kind, bool Configured, bool Completed, bool Locked)
{
    internal static DuoAuthState Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException("Invalid Light Duo authentication state.");
        var names = new HashSet<string>(StringComparer.Ordinal);
        bool? completed = null;
        foreach (var member in root.EnumerateObject())
        {
            // 0.1.10 shipped the same completed boolean twice. Accept that exact
            // legacy response without weakening validation of device identity.
            if (!names.Add(member.Name) && (member.Name != "completed" ||
                member.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
                completed != member.Value.GetBoolean()))
                throw new JsonException("Duplicate member in Light Duo authentication state: " + member.Name);
            if (member.Name == "completed") completed = member.Value.GetBoolean();
        }
        string Text(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String &&
            value.GetString() is { Length: > 0 } text ? text : throw new JsonException("Missing Light Duo " + name + ".");
        bool Flag(string name, bool fallback) => root.TryGetProperty(name, out var value) ? value.GetBoolean() : fallback;
        if (!root.TryGetProperty("configured", out var configured) || configured.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new JsonException("Missing Light Duo account state.");
        return new(Text("id"), Text("kind"), configured.GetBoolean(), completed ?? true, Flag("locked", false));
    }

    internal void EnsureDevice(DeviceDescriptor device)
    {
        var expected = device.Id.Replace("light-duo:", "", StringComparison.OrdinalIgnoreCase);
        if (device.Kind != DeviceKind.LightDuo || Kind != "light-duo" || !string.Equals(Id, expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(AppStrings.IsEnglish
                ? "This address belongs to a different device. Refresh the device list."
                : "Adresa aparține altui dispozitiv. Reîncarcă lista de dispozitive.");
    }
}
