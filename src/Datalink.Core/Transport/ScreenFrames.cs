using Datalink.Core.Protocol;

namespace Datalink.Core.Transport;

/// <summary>What one screen refresh shows: up to two bytes, or nothing.</summary>
public readonly record struct ScreenFrame(byte? First = null, byte? Second = null);

/// <summary>
/// How a monitor draws. The beam needs a moment to return to the top, so a refresh is as long as drawing a few percent more
/// lines than are visible.
/// </summary>
/// <param name="Blanking">All lines divided by the visible ones. 1.06 is in the middle of the usual 1.04 to 1.09.</param>
/// <param name="Adjust">The user's own correction of the line spacing, in percent.</param>
public readonly record struct ScreenTiming(double RefreshRate, double Blanking = 1.06, int Adjust = 0)
{
    public const int Slowest = 50, Fastest = 170;
    public const int AdjustLimit = 20;

    /// <summary>Faster screens have no room for two bytes in one refresh. The original stopped at 90 Hz too.</summary>
    public int BytesPerFrame => RefreshRate < 91 ? 2 : 1;
    public bool Fits => RefreshRate is > Slowest - 2 and < Fastest + 2;

    /// <summary>The distance between two bits, as a part of the screen's height. The watch reads 2048 bits a second.</summary>
    public double Bit => RefreshRate * Blanking * (1 + Adjust / 100.0) / 2048;

    public int Frames(double seconds) => (int)Math.Ceiling(seconds * RefreshRate);
}

/// <summary>
/// The pictures that send data with a CRT monitor, as the original software did. A CRT draws the screen from top to bottom
/// with a single beam, so every white line is a flash of light. The watch reads the lines of a byte from the top: a start
/// bit, which is always a line, then eight bits with the lowest first, where a line is 0 and no line is 1.
/// Positions and pauses were measured from the original's own CRT program, DATCRT.EXE.
/// </summary>
public static class ScreenFrames
{
    const double Centre = 0.4855, LineWidth = 0.008;  // parts of the screen's height
    const int SecondByte = 12;                        // bits after the first: the byte, a stop bit and two bits of pause
    static readonly ScreenFrame Dark = new();

    /// <summary>One flash of the synchronizing signal and the dark frames after it.</summary>
    public static IEnumerable<ScreenFrame> SyncFlash(ScreenTiming screen) => Flash(0x55, screen, screen.Frames(0.035));

    /// <summary>The frames to show one after the other.</summary>
    public static List<ScreenFrame> From(IEnumerable<Packet> packets, ScreenTiming screen)
    {
        var frames = new List<ScreenFrame>();
        var pause = Enumerable.Repeat(Dark, screen.Frames(0.2) + 1);
        foreach (var packet in packets)
        {
            byte[] b = packet.Bytes;
            if (b.Count(x => x == 0x55) >= 100)  // the synchronizing signal has a rhythm of its own
            {
                for (int i = 0; i < 100; i++) frames.AddRange(SyncFlash(screen));
                frames.AddRange(pause);
                for (int i = 0; i < Math.Min(20, b.Count(x => x == 0xAA)); i++) frames.AddRange(Flash(0xAA, screen, Math.Max(1, (int)Math.Round(screen.RefreshRate / 60))));
            }
            else if (screen.BytesPerFrame == 1) frames.AddRange(b.Select(x => new ScreenFrame(x)));
            else for (int i = 0; i < b.Length; i += 2) frames.Add(new(b[i], i + 1 < b.Length ? b[i + 1] : (byte)0));
            frames.AddRange(pause);
        }
        return frames;
    }

    static IEnumerable<ScreenFrame> Flash(byte value, ScreenTiming screen, int dark) =>
        [new(value, screen.BytesPerFrame == 2 ? value : null), .. Enumerable.Repeat(Dark, dark)];

    public static int LineHeight(int screenHeight) => Math.Max(1, (int)(LineWidth * screenHeight));

    /// <summary>The top of every white line of a frame, in pixels from the top of the screen.</summary>
    public static int[] Lines(ScreenFrame frame, int screenHeight, ScreenTiming screen)
    {
        double bit = screen.Bit * screenHeight, length = (screen.BytesPerFrame == 2 ? SecondByte : 0) + 8;
        double top = Math.Max(0, Math.Min(Centre * screenHeight - length / 2 * bit, screenHeight - length * bit - LineHeight(screenHeight)));
        var lines = new List<int>();
        void Add(byte? value, double start)
        {
            if (value is not { } b) return;
            lines.Add((int)start);
            for (int i = 0; i < 8; i++)
                if ((b >> i & 1) == 0) lines.Add((int)(start + bit * (i + 1)));
        }
        Add(frame.First, top);
        Add(frame.Second, top + bit * SecondByte);
        return [.. lines];
    }

    /// <summary>How long after starting the watch gets its first clock setting, which follows the sync and start packets.</summary>
    public static TimeSpan ClockDelay(IEnumerable<Packet> packets, ScreenTiming screen) =>
        TimeSpan.FromSeconds((From(packets.Take(3), screen).Count - screen.Frames(0.2) - 1) / screen.RefreshRate);

    /// <summary>How many refreshes were missed, judging by the time from each frame to the next, in milliseconds.</summary>
    public static int Missed(IEnumerable<double> intervals, double refreshRate) =>
        intervals.Sum(ms => Math.Max(0, (int)Math.Round(ms * refreshRate / 1000) - 1));
}
