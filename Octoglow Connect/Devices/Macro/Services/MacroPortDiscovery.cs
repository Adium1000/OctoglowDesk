using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace OctoglowSender.Devices.Macro.Services;

internal sealed record MacroUsbDevice(string Id, string? Port, string HidPath);

// HID and CDC belong to the same physical Macro when Windows reports the
// same USB ContainerID. Never pool all Macro COM ports across devices.
internal static class MacroPortDiscovery
{
    internal static IReadOnlyList<MacroUsbDevice> FindDevices()
    {
        var hidDevices = NativeHid.EnumerateHidDevices()
            .Where(device => MacropadIdentity.Matches(device) ||
                string.Equals(device.Product?.Trim(), "Octoglow Macro Cloud", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (hidDevices.Length == 0) return [];

        var physical = new Dictionary<string, (Guid? Container, string Path)>(StringComparer.OrdinalIgnoreCase);
        foreach (var hid in hidDevices)
        {
            var parts = hid.Path.Split('#');
            if (parts.Length < 3) continue;
            using var node = Registry.LocalMachine.OpenSubKey(
                $@"SYSTEM\CurrentControlSet\Enum\HID\{parts[1]}\{parts[2]}");
            Guid? container = Guid.TryParse(node?.GetValue("ContainerID")?.ToString(), out var parsed)
                ? parsed : null;
            // A missing ContainerID must not collapse several identical boards
            // into one. Collections on one HID instance share parts[2].
            var prefix = string.Equals(hid.Product?.Trim(), "Octoglow Macro Cloud", StringComparison.OrdinalIgnoreCase)
                ? "cloud:" : "macro:";
            var key = container is { } id ? prefix + id.ToString("N") :
                prefix + "hid-" + Convert.ToHexString(SHA256.HashData(
                    Encoding.UTF8.GetBytes(parts[2].ToUpperInvariant())))[..16].ToLowerInvariant();
            physical.TryAdd(key, (container, hid.Path));
        }

        var available = MacroSerialService.AvailablePorts().ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ports = new List<(string Port, Guid? Container)>();
        using var usbRoot = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB");
        if (usbRoot is not null && available.Count > 0)
        {
            var identities = hidDevices.Select(device => $"VID_{device.VendorId:X4}&PID_{device.ProductId:X4}")
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            foreach (var interfaceName in usbRoot.GetSubKeyNames())
            {
                if (!identities.Any(id => interfaceName.Equals(id, StringComparison.OrdinalIgnoreCase) ||
                    interfaceName.StartsWith(id + "&", StringComparison.OrdinalIgnoreCase))) continue;
                using var usbInterface = usbRoot.OpenSubKey(interfaceName);
                if (usbInterface is null) continue;
                foreach (var instanceName in usbInterface.GetSubKeyNames())
                {
                    using var instance = usbInterface.OpenSubKey(instanceName);
                    using var parameters = instance?.OpenSubKey("Device Parameters");
                    if (parameters?.GetValue("PortName") is not string port || !available.Contains(port)) continue;
                    Guid? container = Guid.TryParse(instance?.GetValue("ContainerID")?.ToString(), out var parsed)
                        ? parsed : null;
                    ports.Add((port, container));
                }
            }
        }

        return ResolveDevices(physical.Select(pair => (pair.Key, pair.Value.Container, pair.Value.Path)).ToArray(), ports);
    }

    internal static IReadOnlyList<MacroUsbDevice> ResolveDevices(
        IReadOnlyList<(string Id, Guid? Container, string Path)> physical,
        IReadOnlyList<(string Port, Guid? Container)> ports)
    {
        var result = new List<MacroUsbDevice>(physical.Count);
        foreach (var device in physical.OrderBy(item => item.Id, StringComparer.OrdinalIgnoreCase))
        {
            var exact = device.Container is { } container
                ? ports.Where(candidate => candidate.Container == container)
                    .Select(candidate => candidate.Port).Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(port => port, StringComparer.OrdinalIgnoreCase).FirstOrDefault()
                : null;
            // Older USB drivers sometimes omit ContainerID. The fallback is
            // safe only when there is exactly one board and one candidate port.
            var fallback = physical.Count == 1 && ports.Count > 0 &&
                (device.Container is null || ports[0].Container is null) &&
                ports.Select(p => p.Port)
                .Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1 ? ports[0].Port : null;
            result.Add(new MacroUsbDevice(device.Id, exact ?? fallback, device.Path));
        }
        return result;
    }

    internal static IReadOnlyList<string> FindPorts(out bool macroPresent)
    {
        var devices = FindDevices();
        macroPresent = devices.Count > 0;
        return devices.Select(device => device.Port).OfType<string>().ToArray();
    }
}
