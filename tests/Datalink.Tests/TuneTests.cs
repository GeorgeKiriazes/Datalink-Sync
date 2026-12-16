using Datalink.Core.Protocol;
using Datalink.Core.Transport;
using Datalink.Core.Tunes;
using Xunit;

namespace Datalink.Tests;

public class TuneTests
{
    /// <summary>The original Timex files, when this copy of the repository has them.</summary>
    static string[] TimexFiles(string folder, string pattern)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "assets", "timex", folder)))
                return Directory.GetFiles(Path.Combine(dir.FullName, "assets", "timex", folder), pattern);
        return [];
    }

    static string Show(SoundTheme t) => string.Join(" / ", t.Slots.Select(s =>
        string.Join("+", s.Select(p => $"{p.Repeat}x{string.Join(",", p.Notes)}")))) + t.LastByte;

    [Fact]
    public void TimexThemesSurviveReadingAndWriting()
    {
        foreach (string file in TimexFiles("sounds", "*.SPC"))
        {
            var theme = SoundTheme.FromFile(file);
            byte[] written = theme.ToFile();
            Assert.Equal(Show(theme), Show(SoundTheme.Parse(written)));
            Assert.True(written.Length <= new FileInfo(file).Length, Path.GetFileName(file));
        }
    }

    [Fact]
    public void TimexWristAppsLoad()
    {
        foreach (string file in TimexFiles("wristapps", "*.ZAP"))
        {
            var app = WristAppFile.Load(file);
            Assert.InRange(app.Code150.Length, 50, 804);
            Assert.InRange(app.Code150s.Length, 50, 804);
            if (app.DefaultText is not { } text) continue;
            // Writing the default text back must give the original program.
            Assert.Equal(app.Code150, app.CodeFor(WatchModel.Datalink150, text));
            Assert.Equal(app.Code150.Length - text.Length + 5, app.CodeFor(WatchModel.Datalink150, "hello").Length);
        }
    }

    [Fact]
    public void BasicThemeFits() => Assert.InRange(SoundTheme.Basic().ToBytes().Length, 20, 100);

    [Fact]
    public void TuneUsingOnlyWatchNotesIsExact()
    {
        // C, D, F, G# exist on the watch, so some key must match almost perfectly.
        var tune = Tune.FromRtttl("test:d=8,o=6,b=120:c,d,f,g#,p,c7");
        Assert.True(tune.AverageError < 0.5, tune.AverageError.ToString());
        Assert.Equal(5, tune.Notes.Where(n => !n.IsRest).Select(n => n.Code).Distinct().Count());
    }

    [Fact]
    public void LongNotesAreSplitAndRepeatedNotesSeparated()
    {
        var tune = Tune.FromRtttl("x:d=1,o=6,b=60:c,c");
        Assert.All(tune.Notes, n => Assert.InRange(n.Steps, 1, 15));
        Assert.Contains(tune.Notes, n => n.IsRest);
    }

    [Theory, InlineData("nonsense"), InlineData("a:d=4:z"), InlineData("a::"), InlineData("a:d=x:c"), InlineData("a:b=0:c")]
    public void BadRingtonesAreRejected(string text) => Assert.Throws<DatalinkException>(() => Tune.FromRtttl(text));

    [Fact]
    public void TooLongATuneIsRejected()
    {
        var notes = Enumerable.Range(0, 300).Select(i => new Note(1 + i % 14, 1)).ToArray();
        var theme = new Tune("long", notes).ApplyTo(SoundTheme.Basic(), [SoundSlot.AlarmBeep], 1);
        Assert.Throws<DatalinkException>(() => theme.ToBytes());
    }

    [Fact]
    public void DamagedThemesAreRejected() =>
        Assert.Throws<DatalinkException>(() => SoundTheme.Parse([5, 200, 1, 2, 3]));

    /// <summary>Runs only when DATALINK_PORT names a port with an adapter, for example COM7.</summary>
    [Fact]
    public async Task SendsTimeAndOneAlarmThroughARealAdapter()
    {
        if (Environment.GetEnvironmentVariable("DATALINK_PORT") is not { } port) return;
        var data = new WatchData();
        data.Clocks.Add(new(1, DateTime.Now, "EST", false));
        data.Alarms.Add(new(1, true, new(9, 0), "Wake up"));
        var packets = PacketBuilder.Build(WatchModel.Datalink150, data);
        double last = 0;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        using var link = new AdapterLink(port);
        await link.PrepareAsync(default);
        var expected = watch.Elapsed + link.ClockDelay(packets);
        TimeSpan? clockSent = null;
        await link.SendAsync(packets, new Progress<SendProgress>(p => { last = p.Fraction; if (p.Step.StartsWith("Alarm")) clockSent ??= watch.Elapsed; }), default);
        Console.WriteLine($"Clock expected at {expected.TotalSeconds:0.0} s, alarm began at {clockSent?.TotalSeconds:0.0} s");
        Console.WriteLine($"Sent {packets.Sum(p => p.Bytes.Length)} bytes in {watch.Elapsed.TotalSeconds:0.0} s, every byte echoed");
        Assert.Contains(port, AdapterLink.PicoPorts());
        await Task.Delay(100);
        Assert.Equal(1, last);
    }
}
