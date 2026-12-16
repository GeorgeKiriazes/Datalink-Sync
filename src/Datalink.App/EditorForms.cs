using System.Globalization;

namespace Datalink.App;

/// <summary>Turns typed dates and times into the original's way of writing them.</summary>
static class Typed
{
    static readonly CultureInfo Us = CultureInfo.GetCultureInfo("en-US");

    public static string Date(string s) => s == "" ? "" : ToDate(s).ToString("M/d/yyyy", Us);
    public static DateOnly ToDate(string s) =>
        DateTime.TryParse(s, Us, out var d) && d.Year is >= 1900 and <= 2099 ? DateOnly.FromDateTime(d) : throw new FormatException("Invalid date!");

    public static string Time(string s, int step = 1)
    {
        if (s == "") return "";
        var t = ToTime(s);
        return Time(t.AddMinutes(-(t.Minute % step)));
    }
    public static string Time(TimeOnly t) => t.ToString("h:mm tt", Us);
    public static TimeOnly ToTime(string s) => DateTime.TryParse(s.All(char.IsAsciiDigit) && s.Length <= 2 ? s + ":00" : s, Us, DateTimeStyles.NoCurrentDateDefault, out var d)
        ? TimeOnly.FromDateTime(d) : throw new FormatException("Invalid time!");
}

/// <summary>A window with the spreadsheet plus the Edit and View menus.</summary>
abstract class GridForm : RetroForm
{
    protected const int Rows = 255;  // the most the watch can hold of one kind
    protected RetroGrid Grid = null!;
    int menuHeight;

    protected GridForm(string title, int w, int h) : base(title, w, h) { }

    /// <summary>Call this last: it moves everything down to make room for the menus.</summary>
    protected void AddMenus(params (string Text, Action Click)[] sorts)
    {
        var menu = new MenuStrip { BackColor = Color.White, RenderMode = ToolStripRenderMode.System, AutoSize = false, Dock = DockStyle.None };
        var edit = new ToolStripMenuItem("&Edit");
        void Item(string text, string keys, Action click)
        {
            var item = new ToolStripMenuItem(text) { ShortcutKeyDisplayString = keys };
            item.Click += (_, _) => click();
            edit.DropDownItems.Add(item);
        }
        Item("Cu&t", "Ctrl+X", () => { Grid.Copy(); Grid.ClearSelected(); });
        Item("&Copy", "Ctrl+C", Grid.Copy);
        Item("&Paste", "Ctrl+V", () => Grid.Paste(false));
        Item("&Insert Paste", "", () => Grid.Paste(true));
        edit.DropDownItems.Add(new ToolStripSeparator());
        Item("I&nsert Row", "", () => Grid.InsertRows(Grid.CurrentCell?.RowIndex ?? 0, 1));
        Item("&Delete Row", "", Grid.DeleteRows);
        var view = new ToolStripMenuItem("&View");
        foreach (var (text, click) in sorts) view.DropDownItems.Add(new ToolStripMenuItem(text, null, (_, _) => click()));
        menu.Items.AddRange([edit, view]);

        menuHeight = 22;
        menu.SetBounds(0, 0, ClientSize.Width, menuHeight);
        foreach (Control c in Controls) c.Top += menuHeight;
        ClientSize = new(ClientSize.Width, ClientSize.Height + menuHeight);
        Controls.Add(menu);
        MainMenuStrip = menu;
        ActiveControl = Grid;
    }

    /// <summary>Reads the filled-in rows. False if something is missing, with that row selected.</summary>
    protected bool ReadRows<T>(List<T> into, Func<int, T> read)
    {
        if (!Grid.Finish()) return false;
        var rows = new List<T>();
        for (int r = 0; r < Grid.RowCount; r++)
        {
            if (Grid.IsBlank(r)) continue;
            try { rows.Add(read(r)); }
            catch (FormatException e)
            {
                Grid.CurrentCell = Grid[0, r];
                Retro.Error(this, $"Row {r + 1}: {e.Message}");
                return false;
            }
        }
        into.Clear();
        into.AddRange(rows);
        return true;
    }

    protected static string Required(string text, string name) => text != "" ? text : throw new FormatException($"The {name} is missing.");
}

sealed class AppointmentsForm : GridForm
{
    static readonly string[] Notices = ["No beep", "At time of appointments", .. Enumerable.Range(1, 6).Select(i => $"{i * 5} minutes before appointments")];
    protected override string HelpTopic => "Appointments";

    public AppointmentsForm(Store store) : base("Appointments", 549, 375)
    {
        Grid = Put(new RetroGrid(Rows, 21, 30, new("Date", 89), new("", 18, CellKind.DateButton), new("Time", 80), new("", 18, CellKind.TimeButton), new("Message", 256, MaxLength: 31)), 23, 24, 509, 196);
        Grid.Tidy = (c, s) => c switch { 0 => Typed.Date(s), 2 => Typed.Time(s, 15), _ => s };  // the watch stores quarter hours
        for (int r = 0; r < Math.Min(Rows, store.Appointments.Count); r++)
        {
            var a = store.Appointments[r];
            Grid.Set(r, Typed.Date(a.Date.ToString("M/d/yyyy", CultureInfo.InvariantCulture)), "", Typed.Time(a.Time), "", a.Message);
        }

        var frame = Frame("", 23, 214, 509, 105);
        var send = Option("&Send Appointments for next", 39, 224, 180, frame, store.SendAppointments);
        var days = Spin(221, 221, 47, store.AppointmentDays, 1, 365, frame);
        var through = Label("", 276, 226, 220, 14, frame);
        void ShowThrough() => through.Text = $"days, through {DateTime.Today.AddDays(days.Value):M/d/yyyy}";
        days.Changed += ShowThrough;
        ShowThrough();
        Label("Watch pre-notification beep:", 63, 254, 168, 14, frame);
        var notice = Combo(233, 250, 233, Notices, store.AppointmentNotice, frame);
        Option("&Do not send Appointments", 39, 285, 180, frame, !store.SendAppointments);

        OkCancelHelp(163, 339, () =>
        {
            if (!ReadRows(store.Appointments, r => new AppointmentRow { Date = Typed.ToDate(Required(Grid.Value(r, 0), "date")), Time = Typed.ToTime(Required(Grid.Value(r, 2), "time")), Message = Grid.Value(r, 4) })) return false;
            (store.SendAppointments, store.AppointmentDays, store.AppointmentNotice) = (send.Checked, days.Value, notice.SelectedIndex);
            return true;
        });
        AddMenus(("Sort by &Date", SortByDate), ("Sort by &Message", () => Grid.SortBy(r => Grid.Value(r, 4))));
    }

    void SortByDate() => Grid.SortBy(r => (Grid.Value(r, 0) == "" ? default : Typed.ToDate(Grid.Value(r, 0)), Grid.Value(r, 2) == "" ? default : Typed.ToTime(Grid.Value(r, 2))));
}

sealed class AnniversariesForm : GridForm
{
    protected override string HelpTopic => "Anniversaries";

    public AnniversariesForm(Store store) : base("Anniversaries", 457, 379)
    {
        Grid = Put(new RetroGrid(Rows, 21, 30, new("Date", 89), new("", 18, CellKind.DateButton), new("Anniversary", 257, MaxLength: 31)), 24, 24, 411, 206);
        Grid.Tidy = (c, s) => c == 0 ? Typed.Date(s) : s;
        for (int r = 0; r < Math.Min(Rows, store.Anniversaries.Count); r++)
            Grid.Set(r, store.Anniversaries[r].Date.ToString("M/d/yyyy", CultureInfo.InvariantCulture), "", store.Anniversaries[r].Text);

        var frame = Frame("Send Options", 24, 233, 411, 79);
        var send = Option("&Send Anniversaries occurring within:", 40, 253, 231, frame, store.SendAnniversaries);
        var range = Combo(279, 251, 108, Store.AnniversaryRanges, store.AnniversaryRange, frame);
        Option("&Do not send Anniversaries", 40, 277, 200, frame, !store.SendAnniversaries);
        OkCancelHelp(117, 335, () =>
        {
            if (!ReadRows(store.Anniversaries, r => new AnniversaryRow { Date = Typed.ToDate(Required(Grid.Value(r, 0), "date")), Text = Grid.Value(r, 2) })) return false;
            (store.SendAnniversaries, store.AnniversaryRange) = (send.Checked, range.SelectedIndex);
            return true;
        });
        AddMenus(("Sort by &Date", () => Grid.SortBy(r => Grid.Value(r, 0) == "" ? default : Typed.ToDate(Grid.Value(r, 0)))), ("Sort by &Anniversary", () => Grid.SortBy(r => Grid.Value(r, 2))));
    }
}

sealed class PhonesForm : GridForm
{
    static readonly string[] Types = ["None", "H - Home", "W - Work", "F - Fax", "C - Cellular", "P - Pager"];
    protected override string HelpTopic => "Phone Numbers";

    public PhonesForm(Store store) : base("Phone Numbers", 626, 378)
    {
        Grid = Put(new RetroGrid(Rows, 21, 30, new("Send", 40, CellKind.Check), new("Name", 261, MaxLength: 31), new("Number", 120, Right: true, MaxLength: 20), new("Type", 115, CellKind.Choice, Choices: Types)), 24, 24, 584, 223);
        Grid.Tidy = (c, s) => c == 2 ? TidyNumber(s) : s;
        for (int r = 0; r < Rows; r++)
        {
            if (r >= store.Phones.Count) { Grid.Set(r, "", "", "", Types[0]); continue; }
            var p = store.Phones[r];
            Grid.Set(r, p.Send ? "1" : "", p.Name, TidyNumber(p.Number), Types.FirstOrDefault(t => p.Type != "" && t.StartsWith(p.Type + " ")) ?? Types[0]);
        }

        var frame = Frame("Send Options", 24, 250, 584, 75);
        var send = Option("&Send selected phone numbers", 39, 272, 220, frame, store.SendPhones);
        Option("&Do not send phone numbers", 39, 296, 220, frame, !store.SendPhones);
        OkCancelHelp(202, 342, () =>
        {
            if (!ReadRows(store.Phones, r => new PhoneRow { Send = Grid.Flag(r), Name = Grid.Value(r, 1), Number = Digits(Grid.Value(r, 2)), Type = Grid.Value(r, 3) is { } t && t.Contains('-') ? t[..1] : "" })) return false;
            store.SendPhones = send.Checked;
            return true;
        });
        AddMenus(("Sort by &Name", () => Grid.SortBy(r => Grid.Value(r, 1))), ("Sort by N&umber", () => Grid.SortBy(r => Digits(Grid.Value(r, 2)))),
            ("Sort by &Send Option", () => Grid.SortBy(r => !Grid.Flag(r))), ("Sort by &Type", () => Grid.SortBy(r => Array.IndexOf(Types, Grid.Value(r, 3)))));
    }

    static string Digits(string s) => string.Concat(s.Where(c => !"-() ./".Contains(c)));

    /// <summary>Shows US numbers as 404-555-5555, like the original. The watch can show digits and C, F, H, P, W.</summary>
    static string TidyNumber(string s)
    {
        string d = Digits(s).ToUpperInvariant().TrimStart('+');
        if (d.Any(c => !char.IsAsciiDigit(c) && !"CFHPW".Contains(c))) throw new FormatException("Invalid phone digit(s) encountered.");
        if (d.Length > 12) throw new FormatException("Phone numbers must be 12 digits or less!");
        return d.Length switch { 10 => $"{d[..3]}-{d[3..6]}-{d[6..]}", 7 => $"{d[..3]}-{d[3..]}", _ => d };
    }
}

sealed class ListsForm : GridForm
{
    static readonly string[] Priorities = ["None", "1 - Highest", "2 - High", "3 - Medium", "4 - Low", "5 - Lowest"];
    protected override string HelpTopic => "Make a List";

    public ListsForm(Store store) : base("Make a List", 509, 381)
    {
        Grid = Put(new RetroGrid(Rows, 21, 30, new("Send", 39, CellKind.Check), new("List Entry", 259, MaxLength: 31), new("Priority", 121, CellKind.Choice, Choices: Priorities)), 24, 25, 467, 228);
        for (int r = 0; r < Rows; r++)
            if (r < store.Lists.Count) Grid.Set(r, store.Lists[r].Send ? "1" : "", store.Lists[r].Text, Priorities[store.Lists[r].Priority]);
            else Grid.Set(r, "", "", Priorities[0]);

        var frame = Frame("Send Options", 24, 256, 467, 75);
        var send = Option("&Send selected list entries", 40, 278, 200, frame, store.SendLists);
        Option("&Do not send list entries", 40, 304, 200, frame, !store.SendLists);
        OkCancelHelp(143, 345, () =>
        {
            if (!ReadRows(store.Lists, r => new ListRow { Send = Grid.Flag(r), Text = Grid.Value(r, 1), Priority = Priority(r) })) return false;
            store.SendLists = send.Checked;
            return true;
        });
        AddMenus(("Sort by &Priority", () => Grid.SortBy(r => Priority(r) == 0 ? 9 : Priority(r))), ("Sort by &List Entry", () => Grid.SortBy(r => Grid.Value(r, 1))), ("Sort by &Send Option", () => Grid.SortBy(r => !Grid.Flag(r))));
    }

    int Priority(int row) => Math.Max(0, Array.IndexOf(Priorities, Grid.Value(row, 2)));
}

sealed class AlarmsForm : GridForm
{
    protected override string HelpTopic => "Alarms";

    public AlarmsForm(Store store) : base("Alarms", 375, 298)
    {
        int count = store.Can.Alarms;
        Grid = Put(new RetroGrid(count, 25, 30, new("Audible", 56, CellKind.Audible), new("Time", 82), new("", 18, CellKind.TimeButton), new("Message", 89, MaxLength: store.Can.AlarmTextLength)), 24, 21, count > 5 ? 293 : 276, 27 + 5 * 25 + 1);
        Grid.Tidy = (c, s) => c == 1 ? Typed.Time(s == "" ? "12:00 AM" : s) : s;
        for (int r = 0; r < count; r++)
        {
            var a = store.Alarms[r];
            Grid.Set(r, a.Audible ? "1" : "", Typed.Time(a.Time), "", a.Message);
            int row = r;
            if (r < 5) Btn("Default", count > 5 ? 319 : 302, 49 + 25 * r, () =>
            {
                int at = row + Grid.FirstDisplayedScrollingRowIndex;
                Grid.Set(at, "", "12:00 AM", "", $"ALARM #{at + 1}");
            }, 54, 23);
        }

        var frame = Frame("Send Options", 24, 178, 336, 64);
        var send = Option("&Send all alarms", 48, 195, 185, frame, store.SendAlarms);
        Option("&Do not send alarms", 48, 217, 185, frame, !store.SendAlarms);
        OkCancelHelp(76, 252, () =>
        {
            if (!Grid.Finish()) return false;
            for (int r = 0; r < count; r++)
                store.Alarms[r] = new() { Audible = Grid.Flag(r), Time = Typed.ToTime(Grid.Value(r, 1)), Message = Grid.Value(r, 3) };
            store.SendAlarms = send.Checked;
            return true;
        });
        ActiveControl = Grid;
    }
}

/// <summary>"Choose a Date", opened by the calendar button in a row.</summary>
sealed class PickDateForm : RetroForm
{
    readonly MonthCalendar calendar = new() { MaxSelectionCount = 1, ShowTodayCircle = true, ShowToday = true };

    PickDateForm(DateTime date) : base("Choose a Date", 273, 248)
    {
        Controls.Add(calendar);
        calendar.Location = new(16, 16);
        calendar.SelectionStart = date;
        var size = calendar.PreferredSize;
        ClientSize = new(size.Width + 32, size.Height + 70);
        int y = size.Height + 32, middle = ClientSize.Width / 2;
        AcceptButton = Btn("&OK", middle - 73, y, () => DialogResult = DialogResult.OK);
        CancelButton = Btn("&Cancel", middle + 8, y, Close);
    }

    public static string? Ask(Form owner, string current)
    {
        DateTime date = DateTime.Today;
        try { if (current != "") date = Typed.ToDate(current).ToDateTime(default); } catch (FormatException) { }
        using var form = new PickDateForm(date);
        return form.ShowDialog(owner) == DialogResult.OK ? form.calendar.SelectionStart.ToString("M/d/yyyy", CultureInfo.InvariantCulture) : null;
    }
}

/// <summary>"Set Alarm Time", opened by the clock button in a row.</summary>
sealed class PickTimeForm : RetroForm
{
    TimeOnly time;

    PickTimeForm(TimeOnly start) : base("Set Time", 201, 137)
    {
        var frame = Frame("Enter desired time", 16, 12, 169, 68);
        var hour = Spin(28, 40, 42, start.Hour % 12 == 0 ? 12 : start.Hour % 12, 1, 12, frame);
        Label(":", 73, 44, 6, 14, frame);
        var minute = Spin(80, 40, 42, start.Minute, 0, 59, frame);
        var half = Combo(128, 41, 48, ["AM", "PM"], start.Hour / 12, frame);
        AcceptButton = Btn("&OK", 28, 96, () =>
        {
            time = new(hour.Value % 12 + 12 * half.SelectedIndex, minute.Value);
            DialogResult = DialogResult.OK;
        });
        CancelButton = Btn("&Cancel", 108, 96, Close);
    }

    public static string? Ask(Form owner, string current)
    {
        TimeOnly start = default;
        try { if (current != "") start = Typed.ToTime(current); } catch (FormatException) { }
        using var form = new PickTimeForm(start);
        return form.ShowDialog(owner) == DialogResult.OK ? Typed.Time(form.time) : null;
    }
}
