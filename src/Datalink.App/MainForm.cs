using Datalink.Core.Protocol;

namespace Datalink.App;

/// <summary>
/// The main window. Everything sits at the original's pixel positions, except that the frame is 46 pixels taller to
/// make room for Play Tunes under Watch Sounds.
/// </summary>
sealed class MainForm : RetroForm
{
    const int Extra = 46;
    readonly Store store;
    readonly PictureButton appointments, anniversaries, phones, lists, time, alarms, wristApps, sounds, tunes;
    readonly SunkenBox memory;
    readonly RetroLabel device;

    public MainForm(Store store) : base("Timex Data Link", 636, 336 + Extra)
    {
        this.store = store;
        MinimizeBox = true;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.CenterScreen;

        Picture("logo-timex", 258, 13);
        Picture("logo-datalink", 207, 40);
        Put(new WatchFace(), 259, 98, 119, 172);

        appointments = Big("A&ppointments", "icon-appointments", 39, 84, () => new AppointmentsForm(store));
        anniversaries = Big("Anni&versaries", "icon-anniversaries", 39, 130, () => new AnniversariesForm(store));
        phones = Big("Phone &Numbers", "icon-phone", 39, 176, () => new PhonesForm(store));
        lists = Big("Make a &List", "icon-list", 39, 222, () => new ListsForm(store));
        time = Big("T&ime Settings", "icon-time", 390, 84, () => new TimeSettingsForm(store));
        alarms = Big("Ala&rms", "icon-alarms", 390, 130, () => new AlarmsForm(store));
        wristApps = Big("&WristApps", "icon-wristapps", 390, 176, () => new WristAppsForm(store));
        sounds = Big("Watch So&unds", "icon-sounds", 390, 222, () => new SoundsForm(store));
        tunes = Big("Play &Tunes", "icon-tunes", 390, 268, () => new TunesForm(store));

        memory = Sunken(40, 279, 199, 23);
        device = Label("", 40, 304, 340);
        var send = Put(new PictureButton("&Send to Watch", "icon-send", large: true), 404, 278 + Extra, 177, 43);
        send.Click += (_, _) => Send();
        ActiveControl = send;
        Paint += (_, e) => PaintFrame(e.Graphics);

        BuildMenu();
        ShowCounts();
        Shown += (_, _) => { if (store.Device == null) RunWizard(); };
    }

    PictureButton Big(string text, string art, int x, int y, Func<Form> open)
    {
        var button = Put(new PictureButton(text, art), x, y, 201, 43);
        button.Click += (_, _) => Open(open());
        return button;
    }

    void Open(Form form)
    {
        using (form)
            if (form.ShowDialog(this) == DialogResult.OK) store.Save();
        ShowCounts();
    }

    /// <summary>The etched frame, with gaps for the logo and the Send button.</summary>
    static void PaintFrame(Graphics g)
    {
        int left = 24, top = 27, right = 608, bottom = 300 + Extra;
        for (int i = 0; i < 2; i++)
        {
            var pen = i == 0 ? Pens.Gray : Pens.White;
            g.DrawLine(pen, left + i, top + i, 250, top + i);
            g.DrawLine(pen, 388, top + i, right - 1 + i, top + i);
            g.DrawLine(pen, left + i, top + i, left + i, bottom + i);
            g.DrawLine(pen, right - 1 + i, top + i, right - 1 + i, bottom + i);
            g.DrawLine(pen, left + i, bottom - 1 + i, 396, bottom - 1 + i);
            g.DrawLine(pen, 589, bottom - 1 + i, right - 1 + i, bottom - 1 + i);
        }
    }

    void ShowCounts()
    {
        var now = DateTime.Now;
        var can = store.Can;
        void Set(PictureButton button, bool supported, int count) { button.Enabled = supported; button.Count = $"({count})"; }

        Set(appointments, can.Appointments, store.AppointmentsToSend(now).Count());
        Set(anniversaries, can.Anniversaries, store.AnniversariesToSend(now).Count());
        Set(phones, true, store.PhonesToSend.Count());
        Set(lists, can.Lists, store.ListsToSend.Count());
        Set(time, true, store.SendTime ? 1 : 0);
        Set(alarms, can.Alarms > 0, store.SendAlarms && can.Alarms > 0 ? store.Alarms.Take(can.Alarms).Count(a => a.Audible) : 0);
        Set(wristApps, can.WristApps, store.SendWristApp && can.WristApps ? 1 : 0);
        Set(sounds, can.SoundOptions, store.SendSounds && can.SoundOptions ? 1 : 0);
        Set(tunes, can.Tunes, store.SendTune && can.Tunes ? 1 : 0);

        double used = (double)PacketBuilder.DatabaseSize(store.ToDatabase(now)) / can.MemoryBytes;
        memory.Fill = used;
        memory.Text = $"{Math.Ceiling(used * 100)}%";
        device.Text = can.Name;
    }

    void BuildMenu()
    {
        var menu = new MenuStrip { BackColor = Color.White, RenderMode = ToolStripRenderMode.System };
        ToolStripMenuItem Top(string text) { var m = new ToolStripMenuItem(text); menu.Items.Add(m); return m; }
        static void Item(ToolStripMenuItem top, string text, Action? click)
        {
            var item = new ToolStripMenuItem(text) { Enabled = click != null };
            item.Click += (_, _) => click?.Invoke();
            top.DropDownItems.Add(item);
        }

        var file = Top("&File");
        Item(file, "&Send Sample Data", SendSample);
        Item(file, "&Import...", () => Open(new ImportForm(store)));
        Item(file, "&Print...", () => Open(new PrintForm(store)));
        Item(file, "&Advanced...", RunWizard);
        Item(file, "&Reset...", Reset);
        file.DropDownItems.Add(new ToolStripSeparator());
        Item(file, "E&xit", Close);

        // Microsoft Schedule+ 1.0 no longer exists, so these are greyed out, as in the original without it.
        var options = Top("&Options");
        Item(options, "Get &Appts from Microsoft Schedule+ 1.0", null);
        Item(options, "Get &Tasks from Microsoft Schedule+ 1.0", null);
        Item(options, "Get &Schedule+ 1.0 Data on Every Send", null);

        var help = Top("&Help");
        Item(help, "Timex Data Link &Software Help", () => HelpForm.Open(this, "Overview"));
        Item(help, "Timex Data Link &Watch Help...", () => HelpForm.Open(this, "Your Watch"));
        Item(help, "Timex Data &Link WristApp Help...", () => HelpForm.Open(this, "WristApps"));
        Item(help, "&Play Tunes Help...", () => HelpForm.Open(this, "Play Tunes"));
        help.DropDownItems.Add(new ToolStripSeparator());
        Item(help, "&Tutorial on Sending Data", () => new TutorialForm(store, sending: false).ShowDialog(this));
        Item(help, "&Contact Information", () => new ContactForm().ShowDialog(this));
        Item(help, "&About Timex Data Link...", () => new AboutForm(store).ShowDialog(this));

        // The menu sits above the window's own area, so all positions below it stay as in the original.
        int height = 22;
        menu.AutoSize = false;
        menu.SetBounds(0, 0, ClientSize.Width, height);
        menu.Dock = DockStyle.None;
        foreach (Control c in Controls) c.Top += height;
        ClientSize = new(ClientSize.Width, ClientSize.Height + height);
        Controls.Add(menu);
        MainMenuStrip = menu;
        menuHeight = height;
    }
    int menuHeight;

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.TranslateTransform(0, menuHeight);
        base.OnPaint(e);
    }

    void Reset()
    {
        if (!Retro.Ask(this, "This deletes everything you have entered and all settings, and starts the app again as if it were new. It cannot be undone.\n\nContinue?")) return;
        Store.Delete();
        store.Device = null;  // so that closing does not save it again
        Application.Restart();
    }

    void RunWizard()
    {
        bool first = store.Device == null;
        using var wizard = new WizardForm(store);
        if (wizard.ShowDialog(this) == DialogResult.OK) store.Save();
        else if (first) store.Device = WatchModel.Datalink150;  // carry on with the most common model; asked again next time
        ShowCounts();
        if (first && wizard.DialogResult != DialogResult.OK) store.Device = null;
    }

    void Send() => SendForm.Run(this, store, store.ToWatchData);

    /// <summary>Like the original: sends one example of everything without touching your own entries.</summary>
    void SendSample()
    {
        SendForm.Run(this, store, now =>
        {
            var data = new WatchData();
            data.Clocks.Add(new(1, now, TimeZones.Local().Abbreviation, false));
            if (store.Can.Alarms > 0) data.Alarms.Add(new(1, true, new(9, 0), "Sample"));
            data.Database = new() { AppointmentNoticeMinutes = 15 };
            data.Database.PhoneNumbers.Add(new("Burdell George", "4045555555", "H"));
            if (store.Can.Appointments) data.Database.Appointments.Add(new(now.Date.AddDays(1).AddHours(10), "Sample Appt"));
            if (store.Can.Anniversaries) data.Database.Anniversaries.Add(new(DateOnly.FromDateTime(now.AddDays(7)), "Sample Birthday"));
            if (store.Can.Lists) data.Database.Lists.Add(new("Sample Task", 1));
            return data;
        });
    }

    protected override void OnFormClosing(FormClosingEventArgs e) { if (store.Device != null) store.Save(); base.OnFormClosing(e); }
}

/// <summary>The watch in the middle of the window, showing the live date and time.</summary>
sealed class WatchFace : Control
{
    string shown = "";

    public WatchFace()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.Selectable, false);
        var timer = new System.Windows.Forms.Timer { Interval = 200, Enabled = true };
        timer.Tick += (_, _) => { if (Current() != shown) Invalidate(); };
        Disposed += (_, _) => timer.Dispose();
    }

    static string Current() => DateTime.Now.ToString("MM-dd-yy|h:mm.ss", System.Globalization.CultureInfo.InvariantCulture);

    protected override void OnPaint(PaintEventArgs e)
    {
        shown = Current();
        Art.Draw(e.Graphics, Art.Get("watch"), 0, 0);
        string[] lines = shown.Split('|');
        Digits(e.Graphics, lines[0], 69);
        Digits(e.Graphics, lines[1], 85);
    }

    // The display is 56 pixels wide, starting at x = 32. Digits line up on the right.
    static void Digits(Graphics g, string text, int y)
    {
        int x = 32 + 54;
        foreach (char c in text.Reverse())
        {
            var image = Art.Get(c switch { '-' => "lcd-dash", ':' => "lcd-colon", '.' => "lcd-dot", _ => "lcd-" + c });
            x -= image.Width;
            Art.Draw(g, image, x, y);
        }
    }
}
