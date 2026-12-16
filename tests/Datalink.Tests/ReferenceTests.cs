using System.Text.Json;
using Xunit;
using Datalink.Core.Protocol;

namespace Datalink.Tests;

/// <summary>
/// Compares our packets with ones made by the Ruby library timex_datalink_client (tools/reference/make_vectors.rb).
/// The inputs here must match that script.
/// </summary>
public class ReferenceTests
{
    static readonly Dictionary<string, string[]> Expected =
        JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText("vectors.json"))!;

    static readonly DateTime T1 = new(2026, 12, 15, 18, 5, 42), T2 = new(1997, 9, 19, 2, 10, 7);

    static void Check(string name, int model, WatchData data) =>
        Assert.Equal(Expected[name], PacketBuilder.Build((WatchModel)model, data).Select(p => Convert.ToHexStringLower(p.Bytes)));

    [Theory, InlineData(1), InlineData(3), InlineData(4)]
    public void Clocks(int model)
    {
        var d = new WatchData();
        d.Clocks.Add(new(1, T1, "EST", true));
        d.Clocks.Add(new(2, T2, "gmt", false, DateStyle.YMD_Dot));
        Check($"clocks_{model}", model, d);
    }

    [Theory, InlineData(1), InlineData(3), InlineData(4)]
    public void Alarms(int model)
    {
        var d = new WatchData();
        d.Alarms.Add(new(1, true, new(9, 0), "Sample"));
        d.Alarms.Add(new(5, false, new(23, 59), "long message~!"));
        Check($"alarms_{model}", model, d);
    }

    [Theory, InlineData(1), InlineData(3), InlineData(4)]
    public void Database(int model)
    {
        var db = new Database { AppointmentNoticeMinutes = 15 };
        db.Appointments.Add(new(new(2027, 1, 31, 10, 15, 0), """Scuba diving "rearm" \ [x]"""));
        db.Appointments.Add(new(new(2026, 12, 31, 23, 45, 0), new string('a', 40)));
        db.Anniversaries.Add(new(new(1977, 5, 1), "Sample Birthday"));
        db.PhoneNumbers.Add(new("Burdell George", "4045555555", "H"));
        db.PhoneNumbers.Add(new("Short", "911"));
        db.PhoneNumbers.Add(new("Twelve", "123456789012", "F"));
        db.Lists.Add(new("Sample Task", 1));
        db.Lists.Add(new("No priority"));
        Check($"database_{model}", model, new WatchData { Database = db });
        Check($"empty_database_{model}", model, new WatchData { Database = new() });
    }

    [Theory, InlineData(3), InlineData(4)]
    public void SoundsAndWristApps(int model)
    {
        byte[] bytes = [.. Enumerable.Range(0, 67).Select(i => (byte)(i * 37 + 5))];
        Check($"extras_{model}", model, new WatchData { Sounds = new(true, false), SoundTheme = bytes, WristApp = bytes });
    }

    [Fact]
    public void Ironman()
    {
        var d = new WatchData { Database = new(), Sounds = new(true, true) };
        d.Clocks.Add(new(1, T1, "EST", true));
        d.Alarms.Add(new(10, true, new(6, 30), "Run twenty km today", 2, 29));
        d.Database.PhoneNumbers.Add(new("Burdell George", "4045555555", "H"));
        d.Database.PhoneNumbers.Add(new("A very long name", "01144123456789", "W"));
        Check("all_9", 9, d);
    }

    [Fact]
    public void BeepwearPro()
    {
        var d = new WatchData { Database = new(), Sounds = new(true, false) };
        d.Clocks.Add(new(1, T1, "EST", true, DateStyle.MDY_Dash, -300));
        d.Clocks.Add(new(2, T2, "GMT", false, DateStyle.DMY_Dot));
        d.Alarms.Add(new(8, true, new(6, 30), "Wake up ~ now"));
        d.Database.PhoneNumbers.Add(new("Burdell George", "4045555555", "H"));
        d.Database.PhoneNumbers.Add(new("A very long name of someone", "01144123456789", "W"));
        Check("all_6", 6, d);
    }

    [Fact]
    public void EBrain()
    {
        var d = new WatchData { Database = new() };
        d.Clocks.Add(new(1, T1, "", true));
        d.Database.PhoneNumbers.Add(new("", "8675309"));
        d.Database.PhoneNumbers.Add(new("", "911"));
        Check("all_7", 7, d);
    }

    [Fact]
    public void PhoneNumberEndingIn00KeepsItsLength() => Assert.Equal(6, WatchEncoding.Phone("123456789000").Length);

    [Fact]
    public void RejectsWhatTheWatchCannotHold()
    {
        var d = new WatchData { SoundTheme = [1, 2, 3] };
        Assert.Throws<DatalinkException>(() => PacketBuilder.Build(WatchModel.Datalink50_70, d));
        var full = new WatchData { Database = new() };
        for (int i = 0; i < 200; i++) full.Database.Lists.Add(new(new string('x', 31)));
        Assert.Throws<DatalinkException>(() => PacketBuilder.Build(WatchModel.Datalink150, full));
    }
}
