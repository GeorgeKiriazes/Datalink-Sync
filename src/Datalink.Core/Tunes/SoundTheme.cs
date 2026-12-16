using Datalink.Core.Protocol;

namespace Datalink.Core.Tunes;

/// <summary>The ten moments at which the watch makes a sound, in the order the watch stores them.</summary>
public enum SoundSlot
{
    ButtonBeep, ReturnToTime, HourlyChime, Confirmation, AppointmentBeep, AlarmBeep, ProgramDownload, Extra,
    CommunicationError, CommunicationDone,
}

/// <summary>Part of a sound: a run of notes and how many times it repeats.</summary>
public sealed record SoundPart(IReadOnlyList<Note> Notes, int Repeat);

/// <summary>
/// A watch sound theme (.SPC file). Layout after the 4-byte file header:
///   1 byte   number of parts (n)
///   10 bytes position of the first part of each slot
///   n bytes  repeat counts; the top bit marks the last part of a sound
///   n bytes  positions of each part's notes
///   notes    one byte each (tone, steps); 0 ends a part
///   1 byte   tone used by the watch itself, kept as it was
/// </summary>
public sealed class SoundTheme
{
    static readonly byte[] FileHeader = [0x25, 0x04, 0x19, 0x69];
    const int FirstCount = 11;

    /// <summary>Positions are single bytes and the theme is loaded below a 256-byte boundary.</summary>
    public const int MaxBytes = 255;

    public SoundPart[][] Slots { get; } = new SoundPart[10][];
    public byte LastByte { get; set; } = 0x03;

    public SoundPart[] this[SoundSlot slot]
    {
        get => Slots[(int)slot];
        set => Slots[(int)slot] = value;
    }

    /// <summary>Plain built-in sounds of our own, so the app works without any Timex files.</summary>
    public static SoundTheme Basic()
    {
        var theme = new SoundTheme();
        SoundPart P(int repeat, params Note[] notes) => new(notes, repeat);
        theme[SoundSlot.ButtonBeep] = [P(1, new Note(0x3, 1))];
        theme[SoundSlot.ReturnToTime] = [P(1, new Note(0x3, 2))];
        theme[SoundSlot.HourlyChime] = [P(2, new Note(0x3, 2), new Note(0xF, 2))];
        theme[SoundSlot.Confirmation] = [P(3, new Note(0x3, 1), new Note(0xF, 1))];
        SoundPart[] ring = [P(20, new Note(0x3, 2), new Note(0xF, 2), new Note(0x3, 2), new Note(0xF, 10))];
        theme[SoundSlot.AppointmentBeep] = theme[SoundSlot.AlarmBeep] = ring;
        theme[SoundSlot.ProgramDownload] = theme[SoundSlot.Extra] = theme[SoundSlot.Confirmation];
        theme[SoundSlot.CommunicationError] = [P(5, new Note(0xA, 3), new Note(0xD, 3))];
        theme[SoundSlot.CommunicationDone] = [P(1, new Note(0x3, 12))];
        return theme;
    }

    public static SoundTheme FromFile(string path) => Parse(File.ReadAllBytes(path));

    public static SoundTheme Parse(ReadOnlySpan<byte> file)
    {
        var d = file.StartsWith(FileHeader) ? file[FileHeader.Length..] : file;
        try
        {
            var theme = new SoundTheme { LastByte = d[^1] };
            int parts = d[0];
            for (int slot = 0; slot < 10; slot++)
            {
                var sound = new List<SoundPart>();
                for (int at = d[1 + slot]; ; at++)
                {
                    if (at < FirstCount || at >= FirstCount + parts) throw new IndexOutOfRangeException();
                    var notes = new List<Note>();
                    for (int n = d[at + parts]; d[n] != 0; n++) notes.Add(Note.FromByte(d[n]));
                    sound.Add(new(notes, d[at] & 0x7F));
                    if ((d[at] & 0x80) != 0) break;
                }
                theme.Slots[slot] = [.. sound];
            }
            return theme;
        }
        catch (IndexOutOfRangeException) { throw new DatalinkException("This is not a valid sound theme file."); }
    }

    /// <summary>The bytes sent to the watch. Identical sounds and note runs are stored once, to save space.</summary>
    public byte[] ToBytes()
    {
        byte[] bytes = Pack();
        return bytes.Length <= MaxBytes ? bytes
            : throw new DatalinkException($"The sounds need {bytes.Length} bytes but only {MaxBytes} fit on the watch.");
    }

    /// <summary>Bytes needed on the watch, even if that is more than fits.</summary>
    public int Size => Pack().Length;

    byte[] Pack()
    {
        var counts = new List<byte>();
        var runs = new List<byte[]>();       // distinct note runs
        var runOfPart = new List<int>();
        var start = new byte[10];
        var seen = new Dictionary<string, byte>();

        for (int slot = 0; slot < 10; slot++)
        {
            string key = string.Join("|", Slots[slot].Select(p => p.Repeat + ":" + Convert.ToHexString(Bytes(p))));
            if (!seen.TryGetValue(key, out start[slot]))
            {
                start[slot] = seen[key] = (byte)(FirstCount + counts.Count);
                for (int i = 0; i < Slots[slot].Length; i++)
                {
                    var part = Slots[slot][i];
                    bool last = i == Slots[slot].Length - 1;
                    counts.Add((byte)(Math.Clamp(part.Repeat, 1, 127) | (last ? 0x80 : 0)));
                    byte[] run = Bytes(part);
                    int at = runs.FindIndex(r => r.AsSpan().SequenceEqual(run));
                    if (at < 0) { at = runs.Count; runs.Add(run); }
                    runOfPart.Add(at);
                }
            }
        }

        int position = FirstCount + counts.Count * 2;
        var runAt = runs.Select(r => { int p = position; position += r.Length; return p; }).ToArray();
        return [(byte)counts.Count, .. start, .. counts, .. runOfPart.Select(r => (byte)runAt[r]), .. runs.SelectMany(r => r), LastByte];

        static byte[] Bytes(SoundPart p) => [.. p.Notes.Select(n => n.ToByte()), 0];
    }

    public byte[] ToFile() => [.. FileHeader, .. ToBytes()];
}
