namespace Datalink.Core.Tunes;

/// <summary>
/// The 14 tones of the Datalink 150 and 150s. Each is the watch's 32,768 Hz crystal divided by a whole number, so only
/// four notes exist (C, D, F, G#) in several octaves. Frequencies were read from the original software, which uses them
/// to preview sounds on the PC.
/// </summary>
public sealed record WatchTone(int Code, string Name, int Frequency)
{
    public const int Rest = 0xF;

    /// <summary>One duration step. The original previews a step as 65 ms.</summary>
    public const int StepMilliseconds = 65;

    /// <summary>From low to high.</summary>
    public static readonly IReadOnlyList<WatchTone> All =
    [
        new(0xB, "G#4", 410), new(0xE, "D5", 585), new(0x7, "F5", 683), new(0xA, "G#5", 819), new(0x1, "C6", 1024),
        new(0xD, "D6", 1170), new(0x6, "F6", 1365), new(0x9, "G#6", 1638), new(0x3, "C7", 2048), new(0xC, "D7", 2341),
        new(0x5, "F7", 2730), new(0x8, "G#7", 3276), new(0x2, "C8", 4096), new(0x4, "F8", 5461),
    ];

    public static WatchTone? FromCode(int code) => All.FirstOrDefault(t => t.Code == code);

    /// <summary>The closest tone and how far off it is, in semitones.</summary>
    public static (WatchTone Tone, double Error) Nearest(double frequency)
    {
        var tone = All.MinBy(t => Math.Abs(Semitones(frequency, t.Frequency)))!;
        return (tone, Math.Abs(Semitones(frequency, tone.Frequency)));
    }

    static double Semitones(double a, double b) => 12 * Math.Log2(a / b);
}

/// <summary>One step of a tune: a tone (or rest) lasting 1 to 15 steps. It takes exactly one byte on the watch.</summary>
public readonly record struct Note(int Code, int Steps)
{
    public bool IsRest => Code is WatchTone.Rest or 0;
    public byte ToByte() => (byte)(Code << 4 | Steps);
    public static Note FromByte(byte b) => new(b >> 4, b & 0xF);
}
