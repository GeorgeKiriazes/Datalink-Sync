using System.Globalization;
using Datalink.Core.Protocol;

namespace Datalink.Core.Tunes;

/// <summary>A tune made of watch notes, and how far it is from the original melody.</summary>
/// <param name="AverageError">Average distance from the intended pitch in semitones; 0 is perfect.</param>
public sealed record Tune(string Name, IReadOnlyList<Note> Notes, double AverageError = 0)
{
    public TimeSpan Length => TimeSpan.FromMilliseconds(Notes.Sum(n => n.Steps) * WatchTone.StepMilliseconds);

    /// <summary>Puts this tune into a theme for the given moments, for example the alarm.</summary>
    public SoundTheme ApplyTo(SoundTheme theme, IEnumerable<SoundSlot> slots, int repeat)
    {
        if (Notes.Count == 0) throw new DatalinkException("The tune has no notes.");
        foreach (var slot in slots) theme[slot] = [new SoundPart(Notes, repeat)];
        return theme;
    }

    /// <summary>
    /// Converts ringtone text (RTTTL, "name:d=4,o=5,b=120:8c,d#6,p") for the watch. The watch only has C, D, F and G#,
    /// so every transposition is tried and the one closest to the melody is used.
    /// </summary>
    public static Tune FromRtttl(string text)
    {
        var parts = text.Trim().Split(':');
        if (parts.Length != 3) throw new DatalinkException("Ringtone text must look like  name:d=4,o=5,b=120:c,d,e");
        int duration = 4, octave = 6, tempo = 63;
        foreach (var setting in parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kv = setting.Split('=');
            if (kv.Length != 2 || !int.TryParse(kv[1], out int v) || v < 1) throw new DatalinkException($"\"{setting}\" is not valid in the ringtone.");
            switch (kv[0].ToLowerInvariant()) { case "d": duration = v; break; case "o": octave = v; break; case "b": tempo = v; break; }
        }

        var melody = new List<(int? Pitch, double Ms)>();
        foreach (var token in parts[2].ToLowerInvariant().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            melody.Add(ParseNote(token, duration, octave, 240000.0 / tempo));
        return FromMelody(parts[0].Trim(), melody);
    }

    static (int? Pitch, double Ms) ParseNote(string token, int duration, int octave, double wholeNoteMs)
    {
        int i = 0;
        while (i < token.Length && char.IsAsciiDigit(token[i])) i++;
        int d = i > 0 ? int.Parse(token[..i], CultureInfo.InvariantCulture) : duration;
        if (i >= token.Length || d < 1) throw new DatalinkException($"\"{token}\" is not a valid note.");
        int step = token[i] == 'h' ? 11 : token[i] == 'p' ? -1 : "c.d.ef.g.a.b".IndexOf(token[i]);
        if (step < 0 && token[i] != 'p' || token[i] == '.') throw new DatalinkException($"\"{token}\" is not a valid note.");
        string rest = token[(i + 1)..];
        bool dotted = rest.Contains('.');
        rest = rest.Replace(".", "");
        if (rest.StartsWith('#')) { step++; rest = rest[1..]; }
        if (rest.Length > 0 && !int.TryParse(rest, out octave)) throw new DatalinkException($"\"{token}\" is not a valid note.");
        return (token[i] == 'p' ? null : 12 * (octave + 1) + step, wholeNoteMs / d * (dotted ? 1.5 : 1));
    }

    /// <param name="melody">MIDI note numbers (null for a rest) with lengths in milliseconds.</param>
    public static Tune FromMelody(string name, IReadOnlyList<(int? Pitch, double Ms)> melody)
    {
        var pitches = melody.Where(n => n.Pitch != null).Select(n => n.Pitch!.Value).ToList();
        if (pitches.Count == 0) throw new DatalinkException("The tune has no notes.");
        // Distinct notes that end up on the same tone make a melody unrecognisable, so that counts against a key too.
        double Cost(int shift)
        {
            var tones = pitches.Select(p => WatchTone.Nearest(Frequency(p + shift))).ToList();
            int merged = pitches.Distinct().Count() - tones.Select(t => t.Tone).Distinct().Count();
            return tones.Average(t => t.Error * t.Error) + merged * 0.25 + Math.Abs(shift) * 1e-4;
        }
        int best = Enumerable.Range(-48, 97).MinBy(Cost);
        double error = pitches.Average(p => WatchTone.Nearest(Frequency(p + best)).Error);

        var notes = new List<Note>();
        for (int i = 0; i < melody.Count; i++)
        {
            int code = melody[i].Pitch is { } p ? WatchTone.Nearest(Frequency(p + best)).Tone.Code : WatchTone.Rest;
            int steps = Math.Max(1, (int)Math.Round(melody[i].Ms / WatchTone.StepMilliseconds));
            // A short gap keeps repeated notes apart.
            bool gap = code != WatchTone.Rest && steps > 1 && i + 1 < melody.Count && melody[i + 1].Pitch == melody[i].Pitch;
            if (gap) steps--;
            for (; steps > 0; steps -= 15) notes.Add(new(code, Math.Min(steps, 15)));
            if (gap) notes.Add(new(WatchTone.Rest, 1));
        }
        return new(name, notes, error);
    }

    static double Frequency(int midi) => 440 * Math.Pow(2, (midi - 69) / 12.0);

    /// <summary>A WAV file of the tune, so it can be heard on the PC. Square wave, like the watch's buzzer.</summary>
    public static byte[] ToWav(IEnumerable<Note> notes, double volume = 0.15)
    {
        const int rate = 44100;
        var samples = new List<short>();
        double phase = 0;
        foreach (var note in notes)
        {
            int count = rate * WatchTone.StepMilliseconds / 1000 * note.Steps;
            double frequency = note.IsRest ? 0 : WatchTone.FromCode(note.Code)!.Frequency;
            for (int i = 0; i < count; i++)
            {
                phase = (phase + frequency / rate) % 1;
                samples.Add(frequency == 0 ? (short)0 : (short)((phase < 0.5 ? 1 : -1) * volume * short.MaxValue));
            }
        }
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        int size = samples.Count * 2;
        w.Write("RIFF"u8); w.Write(36 + size); w.Write("WAVEfmt "u8); w.Write(16);
        w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(size);
        foreach (short s in samples) w.Write(s);
        return ms.ToArray();
    }
}
