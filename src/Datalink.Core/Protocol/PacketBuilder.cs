using static Datalink.Core.Protocol.WatchEncoding;

namespace Datalink.Core.Protocol;

/// <summary>One packet and a plain-language description of it, shown by Preview and Details.</summary>
public sealed record Packet(string Description, byte[] Bytes);

/// <summary>
/// Builds the bytes a watch expects. Ported from the Ruby library timex_datalink_client and tested byte for byte
/// against it. Order: sync pattern, start (names the protocol), the data, end.
/// </summary>
public static class PacketBuilder
{
    /// <summary>A readable list of every packet with its bytes.</summary>
    public static string Describe(IEnumerable<Packet> packets) => string.Join(Environment.NewLine + Environment.NewLine,
        packets.Select((p, i) => $"{i + 1}. {p.Description} ({p.Bytes.Length} bytes)" +
            string.Concat(p.Bytes.Take(80).Chunk(20).Select(line => Environment.NewLine + "   " + string.Join(" ", line.Select(b => b.ToString("X2"))))) +
            (p.Bytes.Length > 80 ? " ..." : "")));

    public static List<Packet> Build(WatchModel model, WatchData data)
    {
        Validate(model, data);
        var list = new List<Packet> { new("Synchronise with the watch", Sync(model)) };
        void Add(string description, params byte[] body) => list.Add(new(description, Wrap(body)));

        Add($"Start (protocol {(int)model})", 0x20, 0, 0, (byte)model);

        if (model == WatchModel.EBrain)
            AddEBrain(list, data);
        else
        {
            foreach (var clock in data.Clocks) AddClock(list, model, clock);
            foreach (var alarm in data.Alarms) AddAlarm(list, model, alarm);
            if (data.Database is { } db) AddDatabase(list, model, db);
            if (data.Sounds is { } s) AddSoundOptions(list, model, s);
            if (data.SoundTheme is { } theme) AddSoundTheme(list, theme);
            if (data.WristApp is { } app) AddWristApp(list, app);
        }

        Add("End", 0x21);
        return list;
    }

    static byte[] Sync(WatchModel model)
    {
        byte[] ping = model == WatchModel.BeepwearPro ? [0x78, 0x56] : [0x78];
        int tail = model == WatchModel.EBrain ? 5 : 40;
        return [.. ping, .. Enumerable.Repeat((byte)0x55, 300), .. Enumerable.Repeat((byte)0xaa, tail)];
    }

    static void AddClock(List<Packet> list, WatchModel model, ClockSetting c)
    {
        var t = c.Time;
        byte zone = (byte)c.Zone, year = (byte)(t.Year % 100), hours = (byte)(c.Is24Hour ? 2 : 1);
        byte weekday = (byte)(((int)t.DayOfWeek + 6) % 7);  // the watch counts from Monday
        string name = string.IsNullOrWhiteSpace(c.Name) ? $"tz{c.Zone}" : c.Name;
        string what = $"Time zone {c.Zone}: {t:yyyy-MM-dd HH:mm:ss} {name}";

        if (model is WatchModel.Datalink50_70 or WatchModel.Ironman)
        {
            list.Add(new(what, Wrap(0x30, zone, (byte)t.Hour, (byte)t.Minute, (byte)t.Month, (byte)t.Day, year,
                weekday, (byte)t.Second, hours)));
            list.Add(new($"Time zone {c.Zone} name: {name}", Wrap([0x31, zone, .. Fixed(name, 3)])));
            return;
        }

        bool beepwear = model == WatchModel.BeepwearPro;
        byte[] letters = beepwear ? Encode(name, BeepwearChars, 3, pad: true) : Fixed(name, 3);
        byte[] offset = beepwear ? [BeepwearOffset(c.UtcOffsetMinutes)] : [];
        list.Add(new(what, Wrap([0x32, zone, (byte)t.Second, (byte)t.Hour, (byte)t.Minute, (byte)t.Month, (byte)t.Day,
            year, .. letters, weekday, .. offset, hours, (byte)c.DateStyle])));
    }

    static byte BeepwearOffset(int minutes) => minutes switch
    {
        // Half- and quarter-hour zones have codes of their own; whole hours count up from 0 or down from 0x20.
        -210 => 0x14, 210 => 0x0d, 270 => 0x0e, 330 => 0x0f, 345 => 0x11, 390 => 0x12, 570 => 0x13,
        _ when minutes % 60 == 0 && minutes is >= -660 and <= 720 => (byte)(minutes < 0 ? 0x20 + minutes / 60 : minutes / 60),
        _ => throw new DatalinkException("The Beepwear Pro does not support this time zone."),
    };

    static void AddAlarm(List<Packet> list, WatchModel model, Alarm a)
    {
        byte n = (byte)a.Number, on = (byte)(a.Audible ? 1 : 0), month = (byte)(a.Month ?? 0), day = (byte)(a.Day ?? 0);
        byte hour = (byte)a.Time.Hour, minute = (byte)a.Time.Minute;
        byte[] body = model switch
        {
            WatchModel.Datalink50_70 => [0x50, n, hour, minute, month, day, .. Fixed(a.Message, 8), on],
            WatchModel.Ironman => [0x50, n, hour, minute, month, day, on, .. Fixed(a.Message, 16)],
            WatchModel.BeepwearPro => [0x51, n, hour, minute, month, day, on, .. Encode(a.Message, BeepwearChars, 16, pad: true)],
            _ => [0x50, n, hour, minute, 0, 0, .. Fixed(a.Message, 8), on],
        };
        list.Add(new($"Alarm {a.Number}: {a.Time:HH:mm} \"{a.Message}\" ({(a.Audible ? "on" : "off")})", Wrap(body)));

        // The 50/70 needs a second packet to switch an alarm off.
        if (model == WatchModel.Datalink50_70 && !a.Audible)
            list.Add(new($"Alarm {a.Number}: switch off", Wrap(0x70, 0x00, (byte)(0x61 + n), 0)));
    }

    static void AddSoundOptions(List<Packet> list, WatchModel model, SoundOptions s)
    {
        byte chime = (byte)(s.HourlyChime ? 1 : 0), beep = (byte)(s.ButtonBeep ? 1 : 0);
        byte[]? body = model switch
        {
            WatchModel.Datalink50_70 => null,
            WatchModel.Ironman => [0x32, (byte)(chime + beep * 2)],
            WatchModel.BeepwearPro => [0x71, chime, beep, 1],  // 1 = normal scroll speed
            _ => [0x71, chime, beep],
        };
        if (body != null)
            list.Add(new($"Hourly chime {(s.HourlyChime ? "on" : "off")}, button beep {(s.ButtonBeep ? "on" : "off")}", Wrap(body)));
    }

    static void AddSoundTheme(List<Packet> list, byte[] theme) =>
        AddBlock(list, "Sound theme", section: 3, theme, clear: false, start: n => [0x90, 0x03, n, (byte)(0x100 - theme.Length)]);

    static void AddWristApp(List<Packet> list, byte[] app) =>
        AddBlock(list, "WristApp", section: 2, app, clear: true, start: n => [0x90, 0x02, n, 1]);

    /// <summary>Large data goes as: optional clear, a header with the packet count, numbered 32-byte parts, finish.</summary>
    static void AddBlock(List<Packet> list, string what, byte section, byte[] data, bool clear, Func<byte, byte[]> start)
    {
        var parts = Paginate([0x91, section], 32, data);
        if (clear) list.Add(new($"{what}: clear old data", Wrap(0x93, section)));
        list.Add(new($"{what}: header ({data.Length} bytes)", Wrap(start((byte)parts.Count))));
        for (int i = 0; i < parts.Count; i++) list.Add(new($"{what}: part {i + 1} of {parts.Count}", Wrap(parts[i])));
        list.Add(new($"{what}: finish", Wrap(0x92, section)));
    }

    // ---- appointments, lists, phone numbers, anniversaries ----

    static void AddDatabase(List<Packet> list, WatchModel model, Database db)
    {
        switch (model)
        {
            case WatchModel.Ironman: AddIronmanDatabase(list, db); return;
            case WatchModel.BeepwearPro:
                byte[] phones = [.. db.PhoneNumbers.SelectMany(BeepwearPhone)];
                AddBlock(list, "Phone numbers", 1, phones, true,
                    n => [0x90, 0x01, n, 0, 0x04, (byte)db.PhoneNumbers.Count, 0]);
                return;
        }

        // Four sections in a fixed order. The header says where each starts and how many entries it has.
        byte[][][] sections =
        [
            db.Appointments.Select(ToRecord).ToArray(), db.Lists.Select(ToRecord).ToArray(),
            db.PhoneNumbers.Select(ToRecord).ToArray(), db.Anniversaries.Select(ToRecord).ToArray(),
        ];
        bool small = model == WatchModel.Datalink50_70;
        int address = small ? 14 : 0x0236;
        var addresses = new List<byte>();
        foreach (var section in sections)
        {
            addresses.Add((byte)(address >> 8));
            addresses.Add((byte)address);
            address += section.Sum(r => r.Length);
        }
        byte year = (byte)(db.Appointments.Count == 0 ? 0 : db.Appointments.Min(a => a.Time).Year % 100);
        byte notice = db.AppointmentNoticeMinutes is { } m ? (byte)(m / 5) : (byte)0xff;
        byte[] header = [.. addresses, .. sections.Select(s => (byte)s.Length), year, notice];
        byte[] records = [.. sections.SelectMany(s => s).SelectMany(r => r)];

        if (!small)
        {
            AddBlock(list, "Database", 1, records, true, n => [0x90, 0x01, n, .. header]);
            return;
        }
        AddSmallDatabase(list, [.. header, .. records]);
    }

    static void AddSmallDatabase(List<Packet> list, byte[] payload)
    {
        var parts = Paginate([0x61], 27, payload);
        list.Add(new($"Database: header ({payload.Length} bytes)", Wrap(0x60, (byte)parts.Count)));
        for (int i = 0; i < parts.Count; i++) list.Add(new($"Database: part {i + 1} of {parts.Count}", Wrap(parts[i])));
        list.Add(new("Database: finish", Wrap(0x62)));
    }

    /// <summary>Bytes the entries take on the watch, for the memory gauge.</summary>
    public static int DatabaseSize(Database db) =>
        db.Appointments.Sum(x => ToRecord(x).Length) + db.Lists.Sum(x => ToRecord(x).Length) +
        db.PhoneNumbers.Sum(x => ToRecord(x).Length) + db.Anniversaries.Sum(x => ToRecord(x).Length);

    static byte[] ToRecord(Appointment a) =>
        Record([(byte)a.Time.Month, (byte)a.Time.Day, (byte)(a.Time.Hour * 4 + a.Time.Minute / 15), .. EepromText(a.Message)]);

    static byte[] ToRecord(ListItem l) => Record([(byte)(l.Priority ?? 0), .. EepromText(l.Text)]);

    static byte[] ToRecord(PhoneNumber p) => Record([.. Phone($"{p.Number} {p.Type}".PadLeft(12)), .. EepromText(p.Name)]);

    static byte[] ToRecord(Anniversary a) => Record([(byte)a.Date.Month, (byte)a.Date.Day, .. EepromText(a.Text)]);

    static void AddIronmanDatabase(List<Packet> list, Database db)
    {
        // Small machine-code fix-up the original software sends before the Ironman's phone book.
        list.Add(new("Prepare memory (1 of 3)", Wrap(0x70, 0x02, 0x40, 0x05, 0xa9, 0x22, 0x5f, 0xe6, 0xb2, 0xe8, 0xbb, 0xe7,
            0xb2, 0xe8, 0xbb, 0xe7, 0xbb, 0xe8, 0xb2, 0xe7, 0xb2, 0x5c, 0xa3, 0x09, 0x26, 0xed, 0x15, 0xa9, 0x01)));
        list.Add(new("Prepare memory (2 of 3)", Wrap(0x70, 0x02, 0x5a, 0xa9, 0x02, 0x14, 0xa9, 0xb6, 0xa9, 0xa4, 0x07, 0x47,
            0xb7, 0xa9, 0xcc, 0x74, 0x6f)));
        list.Add(new("Prepare memory (3 of 3)", Wrap(0x23, 0x02, 0x40)));
        const int laps = 2;
        AddSmallDatabase(list, [0x00, 0x0e, 0x00, 14 + laps * 4, laps, (byte)db.PhoneNumbers.Count,
            .. Encode(" chrono ", Chars), .. db.PhoneNumbers.SelectMany(IronmanPhone)]);
    }

    static byte[] IronmanPhone(PhoneNumber p)
    {
        // Digits that do not fit the number field continue after the name.
        string name = p.Name;
        if (p.Number.Length > 12)
        {
            string rest = "-" + p.Number[12..];
            name = name[..Math.Min(name.Length, Math.Max(0, 15 - rest.Length))] + rest;
        }
        return Record([.. Phone((p.Number + p.Type.PadLeft(2)).PadLeft(12)), .. EepromText(name, 15)]);
    }

    static byte[] BeepwearPhone(PhoneNumber p)
    {
        string name = p.Name;
        if (p.Number.Length > 12)
        {
            string rest = "-" + p.Number[12..Math.Min(30, p.Number.Length)];
            name = name[..Math.Min(name.Length, 30 - rest.Length)] + rest;
        }
        return Record([.. Phone($"{p.Number} {p.Type}".PadLeft(12)), .. Encode(name, BeepwearChars, 31), 0x5c]);
    }

    // ---- DSI e-BRAIN: a talking organiser. Its clock and phone numbers are supported; its speech is not. ----

    static void AddEBrain(List<Packet> list, WatchData data)
    {
        var memory = new List<byte>();
        if (data.Clocks.FirstOrDefault() is { } clock)
        {
            var t = clock.Time;
            int days = (t - new DateTime(2000, 1, 1)).Days, fiveMinutes = (t.Hour * 60 + t.Minute) / 5;
            // No calendar events: a zero count and one empty list of phrases.
            memory.AddRange([0, 0, (byte)t.Hour, (byte)t.Minute, (byte)days, (byte)(days >> 8),
                (byte)fiveMinutes, (byte)(fiveMinutes >> 8), 0x01]);
        }
        if (data.Database is { PhoneNumbers.Count: > 0 } db)
        {
            memory.AddRange([(byte)db.PhoneNumbers.Count, 0]);
            // Names are spoken words on this device, so each is sent empty, followed by the digits.
            var words = db.PhoneNumbers.SelectMany(p => new[] { Array.Empty<int>(), [.. p.Number.Where(char.IsAsciiDigit).Select(c => c - '0' + 1)] });
            memory.AddRange(FourByteGroups([.. words]));
            memory.Add(0x03);
        }
        byte[] welcome = [.. "DSI Toys presents...eBrain!"u8, 0, 0, 0, 0, 0];
        AddBlock(list, "e-BRAIN data", 5, [.. memory], false, n => [0x90, 0x05, n, .. welcome]);
    }

    /// <summary>10-bit values in groups of four: one byte of high bits, then four low bytes.</summary>
    static IEnumerable<byte> FourByteGroups(int[][] lists)
    {
        for (int i = 0; i < lists.Length; i++)
        {
            int terminator = i == lists.Length - 1 ? 0x3ff : 0x3fe;
            foreach (var chunk in lists[i].Append(terminator).Chunk(4))
            {
                int[] g = [.. chunk, .. new int[4 - chunk.Length]];
                yield return (byte)(g[0] / 256 << 6 | g[1] / 256 << 4 | g[2] / 256 << 2 | g[3] / 256);
                foreach (int v in g) yield return (byte)v;
            }
        }
    }

    // ---- checks, so that nothing invalid ever reaches the watch ----

    static void Validate(WatchModel model, WatchData data)
    {
        var can = WatchCapabilities.For(model);
        void Require(bool ok, string message) { if (!ok) throw new DatalinkException(message); }

        foreach (var c in data.Clocks) Require(c.Zone is 1 or 2, "The time zone must be 1 or 2.");
        foreach (var a in data.Alarms)
        {
            Require(a.Number >= 1 && a.Number <= can.Alarms, $"This watch has {can.Alarms} alarms.");
            Require(a.Month is null or (>= 1 and <= 12), "The alarm month is not valid.");
            Require(a.Day is null || a.Day >= 1 && a.Day <= DateTime.DaysInMonth(2000, a.Month ?? 1), "The alarm day is not valid.");
        }
        if (data.SoundTheme is { } s)
        {
            Require(can.Tunes, "This watch does not support changing its sounds.");
            Require(s.Length is > 0 and < 256, "The sound theme must be smaller than 256 bytes.");
        }
        if (data.WristApp is { } w)
        {
            Require(can.WristApps, "This watch does not support WristApps.");
            Require(w.Length is > 0 and <= 804, "The WristApp is too large for the watch.");
        }
        if (data.Database is { } db)
        {
            Require(db.AppointmentNoticeMinutes is null or (>= 0 and <= 30), "The reminder must be 0 to 30 minutes.");
            Require(db.AppointmentNoticeMinutes is null || db.AppointmentNoticeMinutes % 5 == 0, "The reminder must be a multiple of 5 minutes.");
            foreach (var l in db.Lists) Require(l.Priority is null or (>= 1 and <= 5), "List priorities run from 1 to 5.");
            Require(new[] { db.Appointments.Count, db.Lists.Count, db.PhoneNumbers.Count, db.Anniversaries.Count }.Max() < 256,
                "Too many entries: the watch holds at most 255 of each kind.");
            Require(DatabaseSize(db) <= can.MemoryBytes, "Too much data to send!");
        }
    }
}

public sealed class DatalinkException(string message) : Exception(message);
