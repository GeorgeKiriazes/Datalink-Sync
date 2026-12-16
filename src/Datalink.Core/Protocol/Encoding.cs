namespace Datalink.Core.Protocol;

/// <summary>
/// Turns text into the watch's own character codes, and wraps data in packets.
/// Port of the helpers in the Ruby timex_datalink_client library.
/// </summary>
public static class WatchEncoding
{
    public const string Chars = "0123456789abcdefghijklmnopqrstuvwxyz !\"#$%&'()*+,-./:\\;=@?_|<>[]";
    public const string EepromChars = "0123456789abcdefghijklmnopqrstuvwxyz !\"#$%&'()*+,-./:\\;=@?_|<>[";
    public const string BeepwearChars = "0123456789 abcdefghijklmnopqrstuvwxyz!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";
    public const string PhoneChars = "0123456789cfhpw ";

    const int EepromTerminator = 0x3f;

    /// <summary>Each character becomes its position in <paramref name="map"/>; unknown characters become spaces.</summary>
    public static byte[] Encode(string text, string map, int maxLength = int.MaxValue, bool pad = false)
    {
        text = text.ToLowerInvariant();
        if (text.Length > maxLength) text = text[..maxLength];
        if (pad) text = text.PadRight(maxLength);
        return text.Select(c => (byte)(map.IndexOf(c) is var i and >= 0 ? i : map.IndexOf(' '))).ToArray();
    }

    public static byte[] Fixed(string text, int length) => Encode(text, Chars, length, pad: true);

    /// <summary>Free text stored in the watch's memory: 6 bits per character, ending with a terminator.</summary>
    public static byte[] EepromText(string text, int maxLength = 31) =>
        Pack([.. Encode(text, EepromChars, maxLength), EepromTerminator], bits: 6);

    /// <summary>12 phone characters at 4 bits each, always 6 bytes.</summary>
    public static byte[] Phone(string twelveChars) => Pack(Encode(twelveChars, PhoneChars, 12), bits: 4);

    static byte[] Pack(byte[] codes, int bits)
    {
        var packed = new byte[(codes.Length * bits + 7) / 8];
        for (int i = 0; i < codes.Length * bits; i++)
            if ((codes[i / bits] >> (i % bits) & 1) != 0)
                packed[i / 8] |= (byte)(1 << (i % 8));
        return packed;
    }

    /// <summary>Adds the length byte in front and the CRC-16/ARC checksum behind.</summary>
    public static byte[] Wrap(params byte[] body)
    {
        byte[] packet = [(byte)(body.Length + 3), .. body];
        ushort crc = Crc16(packet);
        return [.. packet, (byte)(crc >> 8), (byte)crc];
    }

    public static ushort Crc16(ReadOnlySpan<byte> data)
    {
        ushort crc = 0;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++)
                crc = (ushort)((crc & 1) != 0 ? crc >> 1 ^ 0xA001 : crc >> 1);
        }
        return crc;
    }

    /// <summary>Splits data into numbered packets of at most <paramref name="size"/> bytes.</summary>
    public static List<byte[]> Paginate(byte[] header, int size, byte[] data) =>
        data.Chunk(size).Select((chunk, i) => (byte[])[.. header, (byte)(i + 1), .. chunk]).ToList();

    /// <summary>Puts a length byte (counting itself) in front of a stored record.</summary>
    public static byte[] Record(params byte[] body) => [(byte)(body.Length + 1), .. body];
}
