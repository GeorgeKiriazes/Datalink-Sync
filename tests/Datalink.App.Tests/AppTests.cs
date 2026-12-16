using System.Runtime.InteropServices;
using Datalink.App;
using Datalink.Core.Protocol;
using Datalink.Core.Transport;
using Datalink.Core.Tunes;
using Xunit;

namespace Datalink.AppTests;

public class AppTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory("datalink").FullName;
    static readonly DateTime Now = new(2026, 12, 15, 9, 0, 0);

    public AppTests() => Environment.SetEnvironmentVariable("DATALINK_DATA", folder);
    public void Dispose() => Directory.Delete(folder, true);

    /// <summary>Windows need a single-threaded apartment, which the test runner does not use.</summary>
    static void OnUiThread(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() => { try { action(); } catch (Exception e) { error = e; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) throw new Exception(error.ToString());
    }

    static IEnumerable<Control> All(Control c) => c.Controls.Cast<Control>().SelectMany(x => All(x).Prepend(x));
    static T Find<T>(Form f, string text) where T : Control => All(f).OfType<T>().First(c => c.Text.Replace("&", "") == text);

    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    static void Mouse(Control c, int message, int x, int y, int keys = 1) => SendMessage(c.Handle, message, keys, y << 16 | x);

    [Fact]
    public void EverythingIsSavedAndLoaded()
    {
        var store = Store.Load();
        Assert.Null(store.Device);
        Assert.Equal(10, store.Alarms.Count);
        store.Device = WatchModel.Datalink150s;
        store.Appointments.Add(new() { Date = new(2026, 12, 24), Time = new(18, 30), Message = "Dinner" });
        store.Tunes = [SavedTune.From("x", [new(3, 2)])];
        store.TuneSlots = [SoundSlot.HourlyChime];
        store.Save();
        var again = Store.Load();
        Assert.Equal(WatchModel.Datalink150s, again.Device);
        Assert.Equal(new TimeOnly(18, 30), again.Appointments[0].Time);
        Assert.Equal([new Note(3, 2)], again.Tunes![0].ToTune().Notes);
        Assert.Equal([SoundSlot.HourlyChime], again.TuneSlots);
        Assert.Equal(10, again.Alarms.Count);
    }

    [Fact]
    public void ResetDeletesEverything()
    {
        File.WriteAllText(Path.Combine(folder, "data.json"), "{ broken");
        var store = Store.Load();
        store.Device = WatchModel.Datalink150s;
        store.Save();
        Store.Delete();
        Assert.Empty(Directory.GetFileSystemEntries(folder));
        Assert.Null(Store.Load().Device);
    }

    [Fact]
    public void DamagedFileIsKeptAside()
    {
        File.WriteAllText(Path.Combine(folder, "data.json"), "{ broken");
        Assert.Null(Store.Load().Device);
        Assert.True(File.Exists(Path.Combine(folder, "data.json.damaged")));
    }

    [Fact]
    public void OnlyEntriesInRangeAreSent()
    {
        var store = Store.Load();
        store.Device = WatchModel.Datalink150;
        store.AppointmentDays = 10;
        foreach (int days in new[] { -1, 0, 10, 11 }) store.Appointments.Add(new() { Date = DateOnly.FromDateTime(Now).AddDays(days), Message = "d" + days });
        Assert.Equal(["d0", "d10"], store.AppointmentsToSend(Now).Select(a => a.Message));

        store.Anniversaries.AddRange([new() { Date = new(1990, 1, 5), Text = "January" }, new() { Date = new(2000, 2, 29), Text = "Leap" }, new() { Date = new(1980, 12, 14), Text = "Yesterday" }]);
        Assert.Equal(["January", "Leap"], store.AnniversariesToSend(Now).Select(a => a.Text));
        store.AnniversaryRange = 4;
        Assert.Equal(["January", "Leap", "Yesterday"], store.AnniversariesToSend(Now).Select(a => a.Text));
    }

    [Fact]
    public void NothingIsSentUnlessChosen()
    {
        var store = Store.Load();
        store.Device = WatchModel.Datalink150;
        store.SendAppointments = store.SendAnniversaries = store.SendPhones = store.SendLists = false;
        var data = store.ToWatchData(Now);
        Assert.Empty(data.Clocks);
        Assert.Empty(data.Alarms);
        Assert.True(data is { Database: null, Sounds: null, SoundTheme: null, WristApp: null });
        Assert.Equal(3, PacketBuilder.Build(store.Model, data).Count);
    }

    [Theory, InlineData(WatchModel.Datalink50_70), InlineData(WatchModel.Datalink150), InlineData(WatchModel.Datalink150s), InlineData(WatchModel.BeepwearPro), InlineData(WatchModel.Ironman), InlineData(WatchModel.EBrain)]
    public void EverythingSwitchedOnWorksForEveryWatch(WatchModel model)
    {
        var store = Store.Load();
        store.Device = model;
        store.Appointments.Add(new() { Date = new(2026, 12, 24), Time = new(18, 30), Message = "Dinner" });
        store.Anniversaries.Add(new() { Date = new(1990, 1, 5), Text = "Birthday" });
        store.Phones.Add(new() { Name = "Burdell George", Number = "4045555555", Type = "H" });
        store.Lists.Add(new() { Text = "Milk", Priority = 2 });
        store.SendTime = store.SendAlarms = store.SendSounds = store.SendTune = true;
        store.Tunes = [.. TuneLibrary.StarterTunes().Select(t => SavedTune.From(t.Name, t.Notes))];
        store.Tune = "Level Up";
        store.TuneSlots = [SoundSlot.AlarmBeep];
        Assert.True(PacketBuilder.Build(model, store.ToWatchData(Now)).Count > 4);
    }

    [Fact]
    public void ZoneTimeFollowsTheChosenPlace()
    {
        var zone = new ZoneSetting { Location = TimeZones.All[0].Name };
        var utc = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal(utc.AddMinutes(TimeZones.All[0].OffsetMinutes), zone.Now(utc));
        zone.Daylight = true;
        Assert.Equal(utc.AddMinutes(TimeZones.All[0].OffsetMinutes + 60), zone.Now(utc));
        Assert.True(TimeZones.All.Count > 50);
    }

    [Fact]
    public void StarterTunesFitOnTheWatch()
    {
        foreach (var tune in TuneLibrary.StarterTunes())
        {
            Assert.All(tune.Notes, n => Assert.InRange(n.Steps, 1, 15));
            Assert.InRange(tune.ApplyTo(Catalog.LoadTheme(""), [SoundSlot.AlarmBeep], 4).ToBytes().Length, 30, 120);
        }
    }

    [Fact]
    public void CsvImport()
    {
        var store = Store.Load();
        string file = Path.Combine(folder, "in.csv");
        File.WriteAllText(file, "Date,Time,Text\r\n12/24/2026,6:40 PM,\"Dinner, with \"\"Ann\"\"\"\r\nnonsense,1,2\r\n");
        Assert.Equal((1, 1), Datalink.App.CsvImport.Run(store, file, 0, false));
        Assert.Equal("Dinner, with \"Ann\"", store.Appointments[0].Message);
        Assert.Equal(new TimeOnly(18, 30), store.Appointments[0].Time);
        File.WriteAllText(file, "Ann,(404) 555-5555,work\nBob,123,\n");
        Assert.Equal((2, 0), Datalink.App.CsvImport.Run(store, file, 2, true));
        Assert.Equal(("4045555555", "W", ""), (store.Phones[0].Number, store.Phones[0].Type, store.Phones[1].Type));
    }

    [Fact]
    public void TypedTimesAndDates()
    {
        Assert.Equal("10:00 AM", Typed.Time("10:07", 15));
        Assert.Equal("5:00 PM", Typed.Time("5pm"));
        Assert.Equal("9:00 AM", Typed.Time("9"));
        Assert.Equal("12/24/2026", Typed.Date("12/24/26"));
        Assert.Throws<FormatException>(() => Typed.Date("13/45/2026"));
        Assert.Throws<FormatException>(() => Typed.Time("25:00"));
    }

    [Fact]
    public void EveryHelpPageExists()
    {
        foreach (string topic in HelpForm.Topics) Assert.True(Art.Text("help/" + topic)?.Length > 50, topic);
    }

    [Fact]
    public void AppointmentsWindowSavesWhatWasTyped() => OnUiThread(() =>
    {
        var store = Store.Load();
        using var form = new AppointmentsForm(store);
        form.Show();
        var grid = All(form).OfType<RetroGrid>().Single();
        void Type(int column, string text)
        {
            grid.CurrentCell = grid[column, 0];
            grid.BeginEdit(true);
            grid.EditingControl!.Text = text;
            Assert.True(grid.Finish());
        }
        Type(0, "1/2/27");
        Type(2, "14:20");
        Type(4, "Dentist");
        Assert.Equal("2:15 PM", grid.Value(0, 2));
        grid.InsertRows(0, 1);
        Assert.Equal("Dentist", grid.Value(1, 4));
        grid.SortBy(r => grid.Value(r, 4));
        Assert.Equal("Dentist", grid.Value(0, 4));
        Assert.Equal(255, grid.RowCount);
        Find<Button>(form, "OK").PerformClick();
        Assert.Equal(DialogResult.OK, form.DialogResult);
        Assert.Equal((new DateOnly(2027, 1, 2), new TimeOnly(14, 15), "Dentist"), (store.Appointments[0].Date, store.Appointments[0].Time, store.Appointments[0].Message));
    });

    [Fact]
    public void NewPhoneEntriesAreTicked() => OnUiThread(() =>
    {
        var store = Store.Load();
        using var form = new PhonesForm(store);
        form.Show();
        var grid = All(form).OfType<RetroGrid>().Single();
        grid.CurrentCell = grid[1, 0];
        grid.BeginEdit(true);
        grid.EditingControl!.Text = "Ann";
        grid.Finish();
        Assert.True(grid.Flag(0));
    });

    [Fact]
    public void MelodyIsDrawnWithTheMouse() => OnUiThread(() =>
    {
        const int down = 0x201, move = 0x200, up = 0x202, rightDown = 0x204, rightUp = 0x205;
        var store = Store.Load();
        store.Device = WatchModel.Datalink150;
        using var form = new TunesForm(store);
        form.Show();
        Find<Button>(form, "New").PerformClick();
        var roll = All(form).OfType<MelodyRoll>().Single();
        // Column 0 starts at x = 46, 10 pixels a step; rows are 14 pixels high below an 8 pixel ruler. Row 5 is C7, row 2 G#7.
        Mouse(roll, down, 50, 85); Mouse(roll, move, 85, 85); Mouse(roll, up, 85, 85, 0);
        Mouse(roll, down, 110, 40); Mouse(roll, up, 110, 40, 0);
        Assert.Equal([new Note(0x3, 4), new Note(0xF, 2), new Note(0x8, 2)], roll.Notes);
        // Drag the second note onto the end of the first: the first is cut short, as the watch plays one tone at a time.
        Mouse(roll, down, 110, 40); Mouse(roll, move, 70, 40); Mouse(roll, up, 70, 40, 0);
        Assert.Equal([new Note(0x3, 2), new Note(0x8, 2)], roll.Notes);
        Mouse(roll, rightDown, 50, 85, 2); Mouse(roll, rightUp, 50, 85, 0);
        Assert.Equal([new Note(0xF, 2), new Note(0x8, 2)], roll.Notes);

        Find<RadioButton>(form, "Send Selected Tune").Checked = true;
        Find<Button>(form, "OK").PerformClick();
        Assert.Equal(DialogResult.OK, form.DialogResult);
        Assert.True(store.SendTune);
        Assert.Equal("New Tune", store.Tune);
        Assert.Equal([new Note(0xF, 2), new Note(0x8, 2)], store.ThemeToSend()![SoundSlot.AlarmBeep].Single().Notes);
    });

    [Fact]
    public void OutputTypeIsSavedSoThatOlderVersionsCanReadIt()
    {
        var store = Store.Load();
        store.Output = OutputType.Monitor;
        store.Save();
        store = Store.Load();
        Assert.Equal(OutputType.Monitor, store.Output);
        Assert.False(store.UseAdapter);
        store.Output = OutputType.Adapter;
        Assert.False(store.UseMonitor);
    }

    [Fact]
    public void SimulatedSyncOfOlderVersionsBecomesCrtMonitorWithItsWarning()
    {
        var store = Store.Load();
        (store.Device, store.ShowTutorial) = (WatchModel.Datalink150, false);
        (store.UseAdapter, store.UseMonitor) = (false, false);
        store.Save();
        store = Store.Load();
        Assert.Equal(OutputType.Monitor, store.Output);
        Assert.True(store.ShowTutorial);
        store.ShowTutorial = false;
        store.Save();
        Assert.False(Store.Load().ShowTutorial);  // only once
    }

    [Fact]
    public void OutputPageOffersTheAdapterAndCalibratesTheCrt() => OnUiThread(() =>
    {
        var store = Store.Load();
        (store.Device, store.Output) = (WatchModel.Datalink150, OutputType.Monitor);
        using var form = new WizardForm(store);
        form.Show();
        for (int i = 0; i < 2; i++) Find<Button>(form, "Next >").PerformClick();
        Assert.True(All(form).OfType<Button>().Single(b => b.Text == "C&alibrate").Visible);
        var letters = All(form).OfType<Button>().Where(b => b.Visible && b.Text.Contains('&')).Select(b => char.ToLower(b.Text[b.Text.IndexOf('&') + 1])).ToList();
        Assert.Equal(letters.Count, letters.Distinct().Count());
        var picks = All(form).OfType<Panel>().Single(p => p.Width == 222);
        typeof(Control).GetMethod("OnMouseClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(picks, [new MouseEventArgs(MouseButtons.Left, 1, 20, 100, 0)]);
        Assert.True(All(form).OfType<Button>().Single(b => b.Text == "&Test Adapter").Visible);
    });

    /// <summary>Runs only when DATALINK_SCREEN is set, as it needs a graphics driver. Uses a small, dark part of the screen.</summary>
    [Fact]
    public async Task ScreenSendsEveryFrameOnce()
    {
        if (Environment.GetEnvironmentVariable("DATALINK_SCREEN") is null) return;
        var data = new WatchData();
        data.Clocks.Add(new(1, Now, "EST", false));
        var packets = PacketBuilder.Build(WatchModel.Datalink150, data);
        using var link = new ScreenLink(0, bounds: new(40, 40, 320, 480), light: 0.1f);
        await link.PrepareAsync(default);
        var time = System.Diagnostics.Stopwatch.StartNew();
        await link.SendAsync(packets, null, default);
        double refreshes = time.Elapsed.TotalSeconds * link.Screen.RefreshRate;
        Assert.True(link.Missed == 0, $"{link.Missed} late at {link.Screen.RefreshRate:0.0} Hz");
        int frames = ScreenFrames.From(packets, link.Screen).Count;
        Assert.InRange(refreshes, frames - 1, frames + 5);
    }

    /// <summary>Runs only when DATALINK_PORT names a port with an adapter. Uses the app's own sending window.</summary>
    [Fact]
    public void AppSendsThroughARealAdapter()
    {
        if (Environment.GetEnvironmentVariable("DATALINK_PORT") is not { } port) return;
        OnUiThread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            var store = Store.Load();
            (store.Device, store.UseAdapter, store.SendTime, store.LastPort) = (WatchModel.Datalink150, true, true, port);
            using var form = new TransmitForm(store, now => PacketBuilder.Build(store.Model, store.ToWatchData(now)));
            var end = DateTime.Now.AddSeconds(60);
            var timer = new System.Windows.Forms.Timer { Interval = 200, Enabled = true };
            string last = "";
            timer.Tick += (_, _) =>
            {
                last = string.Join(" | ", All(form).OfType<RetroLabel>().Select(l => l.Text));
                if (last.Contains("completed") || last.Contains("aborted") || DateTime.Now > end) { timer.Stop(); form.Close(); }
            };
            form.ShowDialog();
            Assert.Contains("Transmission completed.", last);
            Assert.Equal(port, store.LastPort);
        });
    }
}
