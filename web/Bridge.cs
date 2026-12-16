using System.Reflection;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using Datalink.App;
using Datalink.Core.Protocol;
using Datalink.Core.Transport;
using Datalink.Core.Tunes;

[assembly: SupportedOSPlatform("browser")]

namespace Datalink.App
{
    /// <summary>Stands in for the Windows app's class of this name, which the shared files use to read the time zones.</summary>
    static class Art
    {
        public static string? Text(string name)
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            return stream == null ? null : new StreamReader(stream, name == "zones" ? Encoding.Latin1 : Encoding.UTF8).ReadToEnd();
        }
    }
}

namespace Datalink.Web
{
    /// <summary>
    /// What the page's JavaScript asks of the shared C# code. Arguments and answers are JSON. The page keeps the user's
    /// data in the same form as the Windows app's data.json, so the two can exchange files.
    /// </summary>
    static partial class Bridge
    {
        const string Folder = "/data", DataFile = Folder + "/data.json";  // in memory only: the browser has no real files here

        static void Main()
        {
            Environment.SetEnvironmentVariable("DATALINK_DATA", Folder);
            Directory.CreateDirectory(Folder);
            // The shared code looks for sounds and WristApps in folders next to the program.
            var assembly = Assembly.GetExecutingAssembly();
            foreach (string name in assembly.GetManifestResourceNames().Where(n => n.StartsWith("file/")))
            {
                // Their names end in .SPC and .ZAP; unlike on Windows, the search for .spc and .zap would not find those.
                string path = Path.Combine(AppContext.BaseDirectory, Path.ChangeExtension(name["file/".Length..], Path.GetExtension(name).ToLowerInvariant()));
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var from = assembly.GetManifestResourceStream(name)!;
                using var to = File.Create(path);
                from.CopyTo(to);
            }
        }

        [JSExport]
        internal static string Call(string what, string arguments)
        {
            try
            {
                using var json = JsonDocument.Parse(arguments);
                return JsonSerializer.Serialize(new { result = Run(what, [.. json.RootElement.EnumerateArray()]) });
            }
            catch (Exception e) when (e is DatalinkException or FormatException) { return JsonSerializer.Serialize(new { error = e.Message }); }
        }

        static object? Run(string what, JsonElement[] a) => what switch
        {
            "start" => Start(),
            "load" => Load(a[0].GetString()!),
            "status" => Status(ToStore(a[0])),
            "build" => Build(ToStore(a[0]), sample: a[1].GetBoolean(), Enum.Parse<OutputType>(a[2].GetString()!), a[3].GetInt32(), a[4].GetDouble()),
            "syncLines" => SyncLines(a[0].GetInt32(), new(a[1].GetDouble(), Adjust: a[2].GetInt32())),
            "date" => a[0].GetString() is { Length: > 0 } d ? new { text = Typed.Date(d), iso = Typed.ToDate(d).ToString("yyyy-MM-dd") } : new { text = "", iso = "" },
            "time" => Typed.Time(a[0].GetString()!, a[1].GetInt32()) is { Length: > 0 } t ? new { text = t, iso = Typed.ToTime(t).ToString("HH:mm:ss") } : new { text = "", iso = "" },
            "wristAppSize" => Catalog.WristApp(a[1].GetString()!)?.CodeFor(ToStore(a[0]).Model, a[2].GetString()).Length ?? 0,
            "import" => Import(ToStore(a[0]), a[1].GetString()!, a[2].GetInt32(), a[3].GetBoolean()),
            "themeSound" => Wav(Catalog.LoadTheme(a[0].GetString()!)[Enum.Parse<SoundSlot>(a[1].GetString()!)], a[2].GetInt32()),
            "steadySound" => Wav([new([new(3, 1), new(15, 7)], 5)], 5),
            "tuneSound" => Tune.ToWav(Notes(a[0].GetString()!)),
            "ringtone" => Tune.FromRtttl(a[0].GetString()!) is var r ? new { name = r.Name, notes = SavedTune.From("", r.Notes).Notes, error = r.AverageError } : null,
            "tuneMemory" => TuneMemory(ToStore(a[0]), Notes(a[1].GetString()!), a[2].EnumerateArray().Select(s => Enum.Parse<SoundSlot>(s.GetString()!)), a[3].GetInt32()),
            _ => throw new ArgumentException(what),
        };

        static IReadOnlyList<Note> Notes(string hex) => new SavedTune { Notes = hex }.ToTune().Notes;

        static byte[] Wav(IEnumerable<SoundPart> parts, int maxRepeats) =>
            Tune.ToWav(parts.SelectMany(p => Enumerable.Repeat(p.Notes, Math.Clamp(p.Repeat, 1, maxRepeats)).SelectMany(n => n)));

        // ---- the user's data ----

        static Store ToStore(JsonElement json)
        {
            File.WriteAllText(DataFile, json.GetRawText());
            return Store.Load();
        }

        static JsonElement ToJson(Store store)
        {
            store.Save();
            return JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(DataFile));
        }

        /// <summary>Reads saved data, or starts afresh if it is empty or damaged.</summary>
        static object Load(string json)
        {
            string aside = DataFile + ".damaged";
            File.Delete(aside);
            File.WriteAllText(DataFile, json == "" ? "{}" : json);
            var store = Store.Load();
            return new { store = ToJson(store), damaged = File.Exists(aside) };
        }

        static object Import(Store store, string csv, int kind, bool replace)
        {
            const string file = Folder + "/import.csv";
            File.WriteAllText(file, csv);
            var (added, skipped) = CsvImport.Run(store, file, kind, replace);
            return new { added, skipped, store = ToJson(store) };
        }

        // ---- what the windows show ----

        static object Start() => new
        {
            version = typeof(Bridge).Assembly.GetName().Version!.ToString(3),
            models = Enum.GetValues<WatchModel>().ToDictionary(m => m.ToString(), WatchCapabilities.For),
            zones = TimeZones.All,
            localZone = TimeZones.Local(),
            themes = Catalog.Themes.Select(t => t.Name),
            wristApps = Catalog.WristApps.Select(w => new { w.Name, w.Description, w.HasText }),
            tones = WatchTone.All,
            starterTunes = TuneLibrary.StarterTunes().Select(t => SavedTune.From(t.Name, t.Notes)),
            help = HelpPages(),
            limits = new { wristAppText = WristAppFile.MaxText, userMemory = Store.UserMemory, sounds = SoundTheme.MaxBytes, stepMs = WatchTone.StepMilliseconds },
        };

        static Dictionary<string, string> HelpPages() => Assembly.GetExecutingAssembly().GetManifestResourceNames()
            .Where(n => n.StartsWith("help/")).ToDictionary(n => n[5..], n => (Art.Text("web" + n) ?? Art.Text(n))!.Trim());

        static object Status(Store store)
        {
            var now = DateTime.Now;
            var can = store.Can;
            return new
            {
                appointments = store.AppointmentsToSend(now).Count(), anniversaries = store.AnniversariesToSend(now).Count(),
                phones = store.PhonesToSend.Count(), lists = store.ListsToSend.Count(),
                alarms = store.SendAlarms ? store.Alarms.Take(can.Alarms).Count(x => x.Audible) : 0,
                memory = (double)PacketBuilder.DatabaseSize(store.ToDatabase(now)) / can.MemoryBytes,
            };
        }

        /// <summary>Room for sounds: one theme may be 255 bytes, and it shares memory with the WristApp being sent.</summary>
        static object TuneMemory(Store store, IReadOnlyList<Note> notes, IEnumerable<SoundSlot> slots, int repeat)
        {
            int app = store.SendWristApp && store.Can.WristApps && Catalog.WristApp(store.WristApp) is { } w ? w.CodeFor(store.Model, store.WristAppText).Length : 0;
            var theme = Catalog.LoadTheme(store.Theme);
            if (notes.Count > 0) new Tune("", notes).ApplyTo(theme, slots, repeat);
            return new { used = theme.Size, room = Math.Min(SoundTheme.MaxBytes, Store.UserMemory - app) };
        }

        // ---- sending ----

        /// <summary>The packets to send now. The time is set ahead by what passes until the watch receives it.</summary>
        /// <param name="height">For a CRT monitor: the screen's height in pixels, and how often it refreshes.</param>
        static object Build(Store store, bool sample, OutputType output, int height, double refreshRate)
        {
            var screen = new ScreenTiming(refreshRate, Adjust: store.LineSpacing);
            if (output == OutputType.Monitor) Check(screen);
            WatchData Gather(DateTime at) => sample ? Sample(store, at) : store.ToWatchData(at);
            var now = DateTime.Now;
            var data = Gather(now);
            var packets = PacketBuilder.Build(store.Model, data);
            if (output != OutputType.Simulated)
            {
                using var link = new AdapterLink("");
                var delay = output == OutputType.Adapter ? link.ClockDelay(packets) : ScreenFrames.ClockDelay(packets, screen);
                packets = PacketBuilder.Build(store.Model, Gather(DateTime.Now + delay));
            }
            return new
            {
                packets = packets.Select(p => new { description = p.Description, bytes = p.Bytes.Select(b => (int)b) }),
                text = SimulatedLink.Describe(packets),
                frames = output == OutputType.Monitor ? ScreenFrames.From(packets, screen).Select(f => ScreenFrames.Lines(f, height, screen)) : null,
                lineHeight = ScreenFrames.LineHeight(height),
                empty = packets.Count <= 3,  // only sync, start and end
                wristApp = data.WristApp?.Length ?? 0,
                mayOverwriteWristApp = data is { WristApp: null, SoundTheme: { } theme } && store.WristAppOnWatch + theme.Length > Store.UserMemory,
            };
        }

        /// <summary>The pictures of the synchronizing signal, to be repeated.</summary>
        static object SyncLines(int height, ScreenTiming screen)
        {
            Check(screen);
            return new { frames = ScreenFrames.SyncFlash(screen).Select(f => ScreenFrames.Lines(f, height, screen)), lineHeight = ScreenFrames.LineHeight(height), limit = ScreenTiming.AdjustLimit };
        }

        static void Check(ScreenTiming screen)
        {
            if (!screen.Fits) throw new DatalinkException($"This screen refreshes {screen.RefreshRate:0} times a second. Choose {ScreenTiming.Slowest} to {ScreenTiming.Fastest} in the display settings.");
        }

        /// <summary>Like the original: one example of everything, without touching the user's own entries.</summary>
        static WatchData Sample(Store store, DateTime now)
        {
            var data = new WatchData { Database = new() { AppointmentNoticeMinutes = 15 } };
            data.Clocks.Add(new(1, now, TimeZones.Local().Abbreviation, false));
            if (store.Can.Alarms > 0) data.Alarms.Add(new(1, true, new(9, 0), "Sample"));
            data.Database.PhoneNumbers.Add(new("Burdell George", "4045555555", "H"));
            if (store.Can.Appointments) data.Database.Appointments.Add(new(now.Date.AddDays(1).AddHours(10), "Sample Appt"));
            if (store.Can.Anniversaries) data.Database.Anniversaries.Add(new(DateOnly.FromDateTime(now.AddDays(7)), "Sample Birthday"));
            if (store.Can.Lists) data.Database.Lists.Add(new("Sample Task", 1));
            return data;
        }
    }
}
