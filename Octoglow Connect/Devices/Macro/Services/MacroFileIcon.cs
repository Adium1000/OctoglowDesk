using System.Runtime.InteropServices;

namespace OctoglowSender.Devices.Macro.Services;

internal static class MacroFileIcon
{
    internal sealed record Pixels(int Width, int Height, byte[] Data);
    internal static Task<Pixels?> ReadAsync(string path) => Task.Run(() => Read(path));

    private static Pixels? Read(string path)
    {
        var com = CoInitializeEx(0, 0);
        var info = new ShellInfo();
        var icon = new IconInfo();
        nint dc = 0;
        try
        {
            if (SHGetFileInfo(path, 0, out info, (uint)Marshal.SizeOf<ShellInfo>(), 0x100) == 0 || info.Icon == 0)
                return null;
            if (!GetIconInfo(info.Icon, out icon) || icon.Color == 0) return null;
            if (GetObject(icon.Color, Marshal.SizeOf<Bitmap>(), out var bitmap) == 0 ||
                bitmap.Width is < 1 or > 256 || bitmap.Height is < 1 or > 256) return null;
            var bytes = new byte[bitmap.Width * bitmap.Height * 4];
            var header = new BitmapInfo { Size = 40, Width = bitmap.Width, Height = -bitmap.Height,
                Planes = 1, BitCount = 32, SizeImage = (uint)bytes.Length };
            dc = GetDC(0);
            if (GetDIBits(dc, icon.Color, 0, (uint)bitmap.Height, bytes, ref header, 0) == 0) return null;
            // Older shell icons can have an empty alpha channel.
            if (!Enumerable.Range(0, bytes.Length / 4).Any(i => bytes[i * 4 + 3] != 0))
                for (var i = 3; i < bytes.Length; i += 4) bytes[i] = 255;
            return new(bitmap.Width, bitmap.Height, bytes);
        }
        finally
        {
            if (dc != 0) ReleaseDC(0, dc);
            if (icon.Color != 0) DeleteObject(icon.Color);
            if (icon.Mask != 0) DeleteObject(icon.Mask);
            if (info.Icon != 0) DestroyIcon(info.Icon);
            if (com >= 0) CoUninitialize();
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellInfo
    {
        public nint Icon; public int Index; public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Display;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type;
    }
    [StructLayout(LayoutKind.Sequential)] private struct IconInfo
    { public int IsIcon; public uint X, Y; public nint Mask, Color; }
    [StructLayout(LayoutKind.Sequential)] private struct Bitmap
    { public int Type, Width, Height, WidthBytes; public ushort Planes, BitsPixel; public nint Bits; }
    [StructLayout(LayoutKind.Sequential)] private struct BitmapInfo
    {
        public uint Size; public int Width, Height; public ushort Planes, BitCount;
        public uint Compression, SizeImage; public int X, Y; public uint Used, Important, Color;
    }
    [DllImport("ole32.dll")] private static extern int CoInitializeEx(nint reserved, uint flags);
    [DllImport("ole32.dll")] private static extern void CoUninitialize();
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern nint SHGetFileInfo(string path, uint attributes, out ShellInfo info, uint size, uint flags);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetIconInfo(nint handle, out IconInfo info);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DestroyIcon(nint handle);
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")] private static extern int GetObject(nint handle, int size, out Bitmap bitmap);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(nint dc, nint bitmap, uint start, uint lines, [Out] byte[] pixels, ref BitmapInfo info, uint usage);
    [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DeleteObject(nint handle);
}
