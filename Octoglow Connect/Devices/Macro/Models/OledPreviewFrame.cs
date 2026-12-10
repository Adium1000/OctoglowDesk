namespace OctoglowSender.Devices.Macro.Models;

internal sealed class OledPreviewFrame
{
    internal const int Width = 128;
    internal const int Height = 32;
    private const int ChunkSize = 64;
    private const int ChunkCount = Width * Height / 8 / ChunkSize;
    private byte[]? _previous;
    private readonly byte[] _pixels = new byte[Width * Height * 4];
    internal byte[] Pixels => _pixels;

    // VIEW chunks can arrive in any order. Publish a frame only after all eight
    // chunks validated; an incomplete reply must leave the last picture intact.
    internal static byte[] Decode(IReadOnlyList<string> lines)
    {
        var frame = new byte[ChunkCount * ChunkSize];
        int seen = 0;
        foreach (var line in lines)
        {
            if (!line.StartsWith("VIEW ", StringComparison.Ordinal)) continue;
            var payload = line.AsSpan(5);
            int separator = payload.IndexOf(' ');
            if (separator <= 0 || !int.TryParse(payload[..separator], out int chunk) ||
                (uint)chunk >= ChunkCount || (seen & (1 << chunk)) != 0)
                throw new InvalidDataException("Invalid OLED chunk index.");
            var hex = payload[(separator + 1)..];
            if (hex.Length != ChunkSize * 2) throw new InvalidDataException("Invalid OLED chunk length.");
            for (int i = 0; i < ChunkSize; i++)
            {
                int high = HexDigit(hex[i * 2]);
                int low = HexDigit(hex[i * 2 + 1]);
                if (high < 0 || low < 0) throw new InvalidDataException("Invalid OLED pixel data.");
                frame[chunk * ChunkSize + i] = (byte)((high << 4) | low);
            }
            seen |= 1 << chunk;
        }
        if (seen != (1 << ChunkCount) - 1) throw new InvalidDataException("Incomplete OLED preview.");
        return frame;
    }

    private static int HexDigit(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        >= 'A' and <= 'F' => c - 'A' + 10,
        >= 'a' and <= 'f' => c - 'a' + 10,
        _ => -1
    };

    // The decoder gives the caller a fresh frame that is never mutated.
    internal bool Update(byte[] frame)
    {
        if (frame.Length != Width * Height / 8) throw new ArgumentException("Invalid OLED frame size.", nameof(frame));
        if (_previous is not null && frame.AsSpan().SequenceEqual(_previous)) return false;
        var pixels = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(_pixels);
        for (int i = 0; i < frame.Length; i++)
        {
            byte bits = frame[i];
            if (_previous is not null && bits == _previous[i]) continue;
            for (int bit = 0; bit < 8; bit++)
                pixels[i * 8 + bit] = (bits & (0x80 >> bit)) != 0 ? uint.MaxValue : 0;
        }
        _previous = frame;
        return true;
    }
}
