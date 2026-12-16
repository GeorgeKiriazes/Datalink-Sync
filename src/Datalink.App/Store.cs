using System.Text.Json;
using System.Text.Json.Serialization;
using Datalink.Core.Protocol;
using Datalink.Core.Tunes;

namespace Datalink.App;

/// <summary>How data gets to the watch.</summary>
enum OutputType { Adapter, Monitor }

/// <summary>Everything the user has entered. Saved as readable JSON in the user's AppData folder.</summary>
sealed class Store
{
    public WatchModel? Device { get; set; }
    public bool UseAdapter { get; set; }
    public bool UseMonitor { get; set; }             // version 1.1 reads this
    [JsonIgnore] public OutputType Output
    {
        get => UseAdapter ? OutputType.Adapter : OutputType.Monitor;
        set => (UseAdapter, UseMonitor) = (value == OutputType.Adapter, value == OutputType.Monitor);
    }
    public static string NameOf(OutputType output) => output == OutputType.Adapter ? "Timex Notebook Adapter" : "CRT Monitor";
    public int LineSpacing { get; set; }             // CRT monitor: correction in percent
    public string Port { get; set; } = "";           // empty: find the adapter automatically
    public string LastPort { get; set; } = "";       // where it was found
    public bool ShowTutorial { get; set; } = true;

    public List<AppointmentRow> Appointments { get; set; } = [];
    public bool SendAppointments { get; set; } = true;
    public int AppointmentDays { get; set; } = 330;
    public int AppointmentNotice { get; set; } = 4;  // 0: no beep, 1: at the time, then steps of 5 minutes before

    public List<AnniversaryRow> Anniversaries { get; set; } = [];
    public bool SendAnniversaries { get; set; } = true;
    public int AnniversaryRange { get; set; } = 2;

    public List<PhoneRow> Phones { get; set; } = [];
    public bool SendPhones { get; set; } = true;

    public List<ListRow> Lists { get; set; } = [];
    public bool SendLists { get; set; } = true;

    public List<AlarmRow> Alarms { get; set; } = [];
    public bool SendAlarms { get; set; }

    public ZoneSetting Zone1 { get; set; } = new();
    public ZoneSetting Zone2 { get; set; } = new();
    public bool SendTime { get; set; }

    public string WristApp { get; set; } = "";
    public string WristAppText { get; set; } = "";
    public bool SendWristApp { get; set; }
    public int WristAppOnWatch { get; set; }         // size of the last WristApp sent; it stays in the watch

    public string Theme { get; set; } = "";
    public bool SendSounds { get; set; }
    public bool HourlyChime { get; set; }
    public bool ButtonBeep { get; set; } = true;

    public List<SavedTune>? Tunes { get; set; }      // null until Play Tunes is first used
    public string Tune { get; set; } = "";
    public List<SoundSlot> TuneSlots { get; set; } = [];
    public int TuneRepeat { get; set; } = 4;
    public bool SendTune { get; set; }

    // ---- files ----

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    /// <summary>A different folder can be given with the DATALINK_DATA environment variable.</summary>
    public static string Folder => Environment.GetEnvironmentVariable("DATALINK_DATA") is { Length: > 0 } custom ? custom
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TimexDataLink");
    static string FilePath => Path.Combine(Folder, "data.json");

    public static Store Load()
    {
        Store store;
        try { store = File.Exists(FilePath) ? JsonSerializer.Deserialize<Store>(File.ReadAllText(FilePath), Json) ?? new() : new(); }
        catch (JsonException)
        {
            // Keep the damaged file rather than overwriting what may be rescued by hand.
            File.Copy(FilePath, FilePath + ".damaged", true);
            store = new();
        }
        // Older versions could simulate sending. That is now a CRT monitor, whose tutorial warns that the screen will flicker.
        if (store is { Device: not null, UseAdapter: false, UseMonitor: false }) (store.Output, store.ShowTutorial) = (OutputType.Monitor, true);
        for (int i = store.Alarms.Count; i < 10; i++) store.Alarms.Add(new() { Message = $"ALARM #{i + 1}" });
        return store;
    }

    public void Save()
    {
        Directory.CreateDirectory(Folder);
        string temporary = FilePath + ".new";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this, Json));
        File.Move(temporary, FilePath, true);
    }

    /// <summary>Deletes everything that was saved, as if the app had never been used.</summary>
    public static void Delete()
    {
        foreach (string ending in new[] { "", ".new", ".damaged" }) File.Delete(FilePath + ending);
    }

    // ---- what will be sent ----

    [JsonIgnore] public WatchModel Model => Device ?? WatchModel.Datalink150;
    [JsonIgnore] public WatchCapabilities Can => WatchCapabilities.For(Model);

    public IEnumerable<AppointmentRow> AppointmentsToSend(DateTime now)
    {
        if (!SendAppointments || !Can.Appointments) return [];
        var today = DateOnly.FromDateTime(now);
        return Appointments.Where(a => a.Date >= today && a.Date <= today.AddDays(AppointmentDays)).OrderBy(a => a.Date).ThenBy(a => a.Time);
    }

    public static readonly string[] AnniversaryRanges = ["Two weeks", "One month", "Three months", "Six months", "One year"];

    public IEnumerable<AnniversaryRow> AnniversariesToSend(DateTime now)
    {
        if (!SendAnniversaries || !Can.Anniversaries) return [];
        var today = DateOnly.FromDateTime(now);
        var last = AnniversaryRange switch
        {
            0 => today.AddDays(14), 1 => today.AddMonths(1), 2 => today.AddMonths(3), 3 => today.AddMonths(6),
            _ => today.AddYears(1).AddDays(-1),
        };
        return Anniversaries.Where(a => Next(a.Date, today) <= last).OrderBy(a => Next(a.Date, today));
    }

    /// <summary>The next time an anniversary comes round. 29 February counts as the 28th in other years.</summary>
    static DateOnly Next(DateOnly date, DateOnly today)
    {
        DateOnly In(int year) => new(year, date.Month, Math.Min(date.Day, DateTime.DaysInMonth(year, date.Month)));
        return In(today.Year) < today ? In(today.Year + 1) : In(today.Year);
    }

    [JsonIgnore] public IEnumerable<PhoneRow> PhonesToSend => SendPhones ? Phones.Where(p => p.Send) : [];
    [JsonIgnore] public IEnumerable<ListRow> ListsToSend => SendLists && Can.Lists ? Lists.Where(l => l.Send).OrderBy(l => l.Priority == 0 ? 9 : l.Priority) : [];

    public Database ToDatabase(DateTime now)
    {
        var db = new Database { AppointmentNoticeMinutes = AppointmentNotice == 0 ? null : (AppointmentNotice - 1) * 5 };
        db.Appointments.AddRange(AppointmentsToSend(now).Select(a => new Appointment(a.Date.ToDateTime(a.Time), a.Message)));
        db.Anniversaries.AddRange(AnniversariesToSend(now).Select(a => new Anniversary(a.Date, a.Text)));
        db.PhoneNumbers.AddRange(PhonesToSend.Select(p => new PhoneNumber(p.Name, p.Number, p.Type == "" ? " " : p.Type)));
        db.Lists.AddRange(ListsToSend.Select(l => new ListItem(l.Text, l.Priority == 0 ? null : l.Priority)));
        return db;
    }

    /// <summary>Watch memory shared by the WristApp and the sounds.</summary>
    public const int UserMemory = 804;

    /// <summary>Gathers everything chosen for sending. Call it just before sending, as it reads the clock.</summary>
    public WatchData ToWatchData(DateTime now)
    {
        var data = new WatchData();
        if (SendTime) data.Clocks.AddRange([Zone1.ToClock(1, now), Zone2.ToClock(2, now)]);
        if (SendAlarms) data.Alarms.AddRange(Alarms.Take(Can.Alarms).Select((a, i) => new Alarm(i + 1, a.Audible, a.Time, a.Message)));

        // The four lists share one block of memory, so sending any of them replaces them all.
        // With all four switched off they are left alone on the watch.
        if (SendPhones || SendAppointments && Can.Appointments || SendAnniversaries && Can.Anniversaries || SendLists && Can.Lists)
            data.Database = ToDatabase(now);

        if (SendSounds && Can.SoundOptions) data.Sounds = new(HourlyChime, ButtonBeep);
        data.SoundTheme = ThemeToSend()?.ToBytes();
        if (SendWristApp && Can.WristApps) data.WristApp = Catalog.WristApp(WristApp)?.CodeFor(Model, WristAppText);

        if (data.WristApp is { } code && data.SoundTheme is { } sound && code.Length + sound.Length > UserMemory)
            throw new DatalinkException($"The WristApp ({code.Length} bytes) and the sounds ({sound.Length} bytes) share {UserMemory} bytes " +
                "on the watch and do not fit together.\n\nShorten the tune or choose a smaller WristApp.");
        return data;
    }

    /// <summary>The chosen theme, with the tune in place of the sounds it was picked for.</summary>
    public SoundTheme? ThemeToSend()
    {
        if (!Can.Tunes || !SendSounds && !SendTune) return null;
        var theme = Catalog.LoadTheme(Theme);
        if (SendTune && Tunes?.FirstOrDefault(t => t.Name == Tune) is { } tune) tune.ToTune().ApplyTo(theme, TuneSlots, TuneRepeat);
        return theme;
    }
}

sealed class AppointmentRow { public DateOnly Date { get; set; } public TimeOnly Time { get; set; } public string Message { get; set; } = ""; }
sealed class AnniversaryRow { public DateOnly Date { get; set; } public string Text { get; set; } = ""; }
sealed class PhoneRow { public bool Send { get; set; } = true; public string Name { get; set; } = ""; public string Number { get; set; } = ""; public string Type { get; set; } = ""; }
sealed class ListRow { public bool Send { get; set; } = true; public string Text { get; set; } = ""; public int Priority { get; set; } }
sealed class AlarmRow { public bool Audible { get; set; } public TimeOnly Time { get; set; } public string Message { get; set; } = ""; }

sealed class ZoneSetting
{
    public string Location { get; set; } = "";       // empty until Time Settings is used: the PC's own time
    public string Label { get; set; } = "";
    public bool Daylight { get; set; }
    public bool Is24Hour { get; set; }

    public DateTime Now(DateTime now) => TimeZones.Find(Location) is { } zone
        ? now.ToUniversalTime().AddMinutes(zone.OffsetMinutes + (Daylight ? 60 : 0)) : now;

    public ClockSetting ToClock(int zone, DateTime now)
    {
        var entry = TimeZones.Find(Location) ?? TimeZones.Local();
        return new(zone, Now(now), Label == "" ? entry.Abbreviation : Label, Is24Hour, UtcOffsetMinutes: entry.OffsetMinutes);
    }
}

/// <summary>A tune as saved: note bytes in hex, exactly as the watch gets them.</summary>
sealed class SavedTune
{
    public string Name { get; set; } = "";
    public string Notes { get; set; } = "";

    public Tune ToTune() => new(Name, [.. Convert.FromHexString(Notes).Select(Note.FromByte)]);
    public static SavedTune From(string name, IEnumerable<Note> notes) => new() { Name = name, Notes = Convert.ToHexString([.. notes.Select(n => n.ToByte())]) };
}

sealed record TimeZoneEntry(string Name, string Abbreviation, int OffsetMinutes);

/// <summary>Time zones: the original's list if this build has it, otherwise the ones Windows knows.</summary>
static class TimeZones
{
    public static readonly IReadOnlyList<TimeZoneEntry> All = Load();

    static List<TimeZoneEntry> Load()
    {
        var list = new List<TimeZoneEntry>();
        foreach (string line in (Art.Text("zones") ?? "").Split('\n'))
        {
            // Example line, with © as the separator:  TZ000=U.S. Eastern Time©EST©-5©0
            string[] f = line.Trim()[(line.IndexOf('=') + 1)..].Split((char)0xA9);
            if (line.StartsWith("TZ") && f.Length >= 4 && int.TryParse(f[2], out int hours) && int.TryParse(f[3], out int minutes))
                list.Add(new(f[0], f[1], hours * 60 + (hours < 0 ? -Math.Abs(minutes) : minutes)));
        }
        if (list.Count == 0)
            list.AddRange(TimeZoneInfo.GetSystemTimeZones().Select(z => new TimeZoneEntry(z.DisplayName, Initials(z.StandardName), (int)z.BaseUtcOffset.TotalMinutes)));
        return list;
    }

    static string Initials(string name)
    {
        string initials = string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w[0]));
        return (initials.Length == 3 ? initials : name[..Math.Min(3, name.Length)]).ToUpperInvariant();
    }

    public static TimeZoneEntry? Find(string name) => All.FirstOrDefault(z => z.Name == name);

    /// <summary>The entry that fits the PC's time zone best.</summary>
    public static TimeZoneEntry Local()
    {
        var here = TimeZoneInfo.Local;
        return Find(here.DisplayName) ?? All.FirstOrDefault(z => z.OffsetMinutes == (int)here.BaseUtcOffset.TotalMinutes) ?? All[0];
    }
}

/// <summary>Sound themes and WristApps found in the program's folder. More can be added by dropping files in.</summary>
static class Catalog
{
    static string[] Files(string folder, string pattern)
    {
        string path = Path.Combine(AppContext.BaseDirectory, folder);
        return Directory.Exists(path) ? Directory.GetFiles(path, pattern) : [];
    }

    // Names and order as listed by the original
    static readonly (string File, string Name)[] Known =
    [
        ("DEFAULT", "Default Tones"), ("DEFHIGH", "High Tones"), ("DEFLOW", "Low Tones"), ("MAINLINE", "Short Appt Tones"),
        ("DOESIT", "Easy Does It"), ("GROOVES", "Groovin"), ("LIVING", "Easy Living"), ("PAISLEY", "Paisley"), ("SPICY", "Spicy"), ("WILD", "Wild"),
    ];

    public static readonly IReadOnlyList<(string Name, string Path)> Themes = FindThemes();

    static List<(string, string)> FindThemes()
    {
        var files = Files("Sounds", "*.spc").ToList();
        var list = new List<(string, string)>();
        foreach (var (file, name) in Known)
            if (files.Find(f => Path.GetFileNameWithoutExtension(f).Equals(file, StringComparison.OrdinalIgnoreCase)) is { } path)
            {
                list.Add((name, path));
                files.Remove(path);
            }
        list.AddRange(files.Select(f => (Path.GetFileNameWithoutExtension(f), f)));
        if (list.Count == 0) list.Add(("Plain Beeps", ""));
        return list;
    }

    public static SoundTheme LoadTheme(string name)
    {
        string path = Themes.FirstOrDefault(t => t.Name == name).Path ?? Themes[0].Path;
        return path == "" ? SoundTheme.Basic() : SoundTheme.FromFile(path);
    }

    public static readonly IReadOnlyList<WristAppFile> WristApps = FindWristApps();

    static List<WristAppFile> FindWristApps()
    {
        var list = new List<WristAppFile>();
        foreach (string file in Files("WristApps", "*.zap"))
            try { list.Add(WristAppFile.Load(file)); }
            catch (DatalinkException) { }  // skip a damaged file, keep the rest
        return [.. list.OrderBy(a => a.Name)];
    }

    public static WristAppFile? WristApp(string name) => WristApps.FirstOrDefault(a => a.Name == name);
}
