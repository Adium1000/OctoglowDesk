namespace OctoglowSender;

public enum DeviceKind
{
    DeskClock,
    Macro,
    MacroCloud,
    LightDuo,
}

/// <summary>
/// A device known by the hub. Records are immutable so UI consumers always get a
/// coherent snapshot when a discovery result arrives from a background thread.
/// </summary>
public sealed record DeviceDescriptor(
    string Id,
    DeviceKind Kind,
    string DisplayName,
    string Detail,
    bool IsOnline,
    string? Address = null,
    int Port = 0,
    DateTimeOffset? LastSeen = null,
    bool CanSignIn = true)
{
    public static DeviceDescriptor DeskClock(string address, int port, bool isOnline, string detail,
        bool canSignIn = true) => new(
        Id: $"clock:{address.Trim().ToLowerInvariant()}:{port}",
        Kind: DeviceKind.DeskClock,
        DisplayName: "Octoglow Clock",
        Detail: detail,
        IsOnline: isOnline,
        Address: address.Trim(),
        Port: port,
        LastSeen: isOnline ? DateTimeOffset.UtcNow : null,
        CanSignIn: canSignIn);

    public static DeviceDescriptor LightDuo(string id, string address, int port, bool online, string detail) => new(
        Id: "light-duo:" + id.ToLowerInvariant(), Kind: DeviceKind.LightDuo,
        DisplayName: "Octoglow Light Duo", Detail: detail, IsOnline: online,
        Address: address, Port: port, LastSeen: online ? DateTimeOffset.UtcNow : null);

    public static DeviceDescriptor Macro(string id, bool isOnline, string detail) => new(
        Id: id,
        Kind: DeviceKind.Macro,
        DisplayName: "Octoglow Macro",
        Detail: detail,
        IsOnline: isOnline,
        LastSeen: isOnline ? DateTimeOffset.UtcNow : null);

    public static DeviceDescriptor MacroCloud(string id, bool isOnline, string detail) => new(
        Id: id,
        Kind: DeviceKind.MacroCloud,
        DisplayName: "Octoglow Macro Cloud",
        Detail: detail,
        IsOnline: isOnline,
        LastSeen: isOnline ? DateTimeOffset.UtcNow : null);
}
