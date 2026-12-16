using System.Globalization;
using System.Media;
using Datalink.Core.Protocol;
using Datalink.Core.Transport;
using Datalink.Core.Tunes;

namespace Datalink.App;

sealed class TimeSettingsForm : RetroForm
{
    protected override string HelpTopic => "Time Settings";

    public TimeSettingsForm(Store store) : base("Time Settings", 459, 450)
    {
        var pc = Frame("PC clock", 28, 12, 401, 97);
        Sunken(44, 36, 265, 25, pc, TimeZoneInfo.Local.DisplayName);
        Btn("Set &PC clock", 128, 72, OpenWindowsClock, 94, 25, pc);
        var refresh = new List<Action>();
        AddClock(pc, 320, 30, () => DateTime.Now, () => false);

        var watch = Frame("Watch settings", 28, 112, 401, 201);
        var read1 = Zone(store.Zone1, "Time zone 1:", 133);
        Line(44, 217, 371, watch);
        var read2 = Zone(store.Zone2, "Time zone 2:", 225);

        var options = Frame("Send Options", 28, 316, 401, 69);
        var send = Option("&Send new time and time zones", 44, 337, 250, options, store.SendTime);
        Option("&Do not send new time and time zones", 44, 360, 250, options, !store.SendTime);
        OkCancelHelp(118, 404, () =>
        {
            (store.Zone1, store.Zone2, store.SendTime) = (read1(), read2(), send.Checked);
            return true;
        });

        var timer = new System.Windows.Forms.Timer { Interval = 250, Enabled = true };
        timer.Tick += (_, _) => refresh.ForEach(r => r());
        Disposed += (_, _) => timer.Dispose();
        refresh.ForEach(r => r());

        void AddClock(Control parent, int x, int y, Func<DateTime> now, Func<bool> is24)
        {
            Label("Time / Date:", x, y - 3, 90, 14, parent);
            var time = Sunken(x, y + 18, 95, 22, parent);
            var date = Sunken(x, y + 46, 95, 22, parent);
            refresh.Add(() =>
            {
                var t = now();
                time.Text = t.ToString(is24() ? "HH: mm: ss" : "hh: mm: ss  tt", CultureInfo.InvariantCulture);
                date.Text = t.ToString("MM / dd / yyyy", CultureInfo.InvariantCulture);
            });
        }

        Func<ZoneSetting> Zone(ZoneSetting z, string title, int y)
        {
            var here = TimeZones.Local();
            Label(title, 44, y - 4, 120, 14, watch);
            var names = TimeZones.All.Select(t => t.Name).ToList();
            var place = Combo(45, y + 15, 209, names, names.IndexOf(z.Location == "" ? here.Name : z.Location), watch);
            place.DropDownWidth = 320;
            var label = Entry(z.Label == "" ? here.Abbreviation : z.Label, 265, y + 15, 45, watch);
            label.MaxLength = 3;
            label.TextAlign = HorizontalAlignment.Center;
            label.CharacterCasing = CharacterCasing.Upper;
            var daylight = Check("Currently in daylight savings time", 44, y + 41, 230, watch, z.Location == "" ? TimeZoneInfo.Local.IsDaylightSavingTime(DateTime.Now) : z.Daylight);
            var is24 = Check("Use 24 Hour Format", 44, y + 60, 180, watch, z.Is24Hour);
            place.SelectedIndexChanged += (_, _) => label.Text = TimeZones.All[place.SelectedIndex].Abbreviation;
            ZoneSetting Read() => new() { Location = names[place.SelectedIndex], Label = label.Text.Trim(), Daylight = daylight.Checked, Is24Hour = is24.Checked };
            AddClock(watch, 320, y, () => Read().Now(DateTime.Now), () => is24.Checked);
            return Read;
        }
    }

    /// <summary>The original changed the PC clock itself. Windows sets its own clock now, so its settings page is opened.</summary>
    void OpenWindowsClock()
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:dateandtime") { UseShellExecute = true }); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { Retro.Info(this, "Open Windows Settings, Time & language, to set the PC clock."); }
    }
}

sealed class WristAppsForm : RetroForm
{
    protected override string HelpTopic => "WristApps";

    public WristAppsForm(Store store) : base("WristApps", 605, 326)
    {
        var apps = Catalog.WristApps;
        var chosen = Sunken(14, 22, 209, 23);
        var list = ListOf(14, 60, 209, 121, apps.Select(a => a.Name));
        var description = Put(Retro.Use(new TextBox { Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Retro.Face, TabStop = false }, Retro.Bold), 396, 26, 185, 234);
        var panel = Sunken(392, 22, 195, 243);
        panel.SendToBack();
        string text = store.WristAppText;
        var configure = Btn("&Input/Configure...", 244, 85, () => { if (NoteForm.Ask(this, text) is { } t) text = t; }, 121);

        // The description panel folds away, as in the original.
        Button? fold = null;
        fold = Btn("D&escription >>", 244, 20, () => Fold(ClientSize.Width > 400), 121);
        void Fold(bool away) { ClientSize = new(away ? 381 : 605, 326); fold!.Text = away ? "D&escription >>" : "D&escription <<"; }
        Btn("&WristApp Help...", 244, 53, () => HelpForm.Open(this, HelpTopic), 121);

        var frame = Frame("Send Options", 14, 190, 353, 75);
        var send = Option("&Send Selected WristApp", 30, 211, 209, frame, store.SendWristApp);
        var dont = Option("&Do not send a WristApp", 30, 235, 209, frame, !store.SendWristApp);
        OkCancelHelp(68, 287, () =>
        {
            store.SendWristApp = send.Checked && list.SelectedIndex >= 0;
            store.WristApp = list.SelectedItem as string ?? "";
            store.WristAppText = text;
            return true;
        });

        list.SelectedIndexChanged += (_, _) =>
        {
            var app = apps[list.SelectedIndex];
            chosen.Text = app.Name;
            description.Text = $"{app.Name}\r\n\r\n{app.Description.ReplaceLineEndings("\r\n")}\r\n\r\nSize: {app.CodeFor(store.Model, text).Length} of {Store.UserMemory} bytes";
            configure.Visible = app.HasText;
        };
        configure.Visible = false;
        if (apps.Count == 0)
        {
            chosen.Text = "None installed";
            description.Text = "There are no WristApps in this build.\r\n\r\nPut WristApp files (.zap) in the WristApps folder next to the program and start it again.";
            send.Enabled = false;
            dont.Checked = true;
        }
        else list.SelectedIndex = Math.Max(0, list.Items.IndexOf(store.WristApp));
    }
}

/// <summary>The text for the Note WristApp.</summary>
sealed class NoteForm : RetroForm
{
    readonly TextBox box;

    NoteForm(string text) : base("Timex Data Link Note", 338, 190)
    {
        Label("Text to show on the watch:", 16, 14, 250);
        box = Put(Retro.Use(new TextBox { Multiline = true, MaxLength = WristAppFile.MaxText, Text = text, ScrollBars = ScrollBars.Vertical }, Retro.Bold), 16, 34, 306, 92);
        var count = Label("", 16, 130, 306, font: Retro.Plain);
        void Show() => count.Text = $"{box.TextLength} of {WristAppFile.MaxText} characters. Leave empty for the standard text.";
        box.TextChanged += (_, _) => Show();
        Show();
        AcceptButton = Btn("&OK", 97, 152, () => DialogResult = DialogResult.OK);
        CancelButton = Btn("&Cancel", 179, 152, Close);
    }

    public static string? Ask(Form owner, string text)
    {
        using var form = new NoteForm(text);
        return form.ShowDialog(owner) == DialogResult.OK ? form.box.Text.ReplaceLineEndings(" ").Trim() : null;
    }
}

sealed class SoundsForm : RetroForm
{
    // Order as in the original's list
    public static readonly (string Name, SoundSlot Slot)[] Slots =
    [
        ("Alarm Beep", SoundSlot.AlarmBeep), ("Appointment Beep", SoundSlot.AppointmentBeep), ("Hourly Chime", SoundSlot.HourlyChime),
        ("Confirmation", SoundSlot.Confirmation), ("Button Beep", SoundSlot.ButtonBeep), ("Return To Time", SoundSlot.ReturnToTime),
        ("Program Download", SoundSlot.ProgramDownload), ("Extra", SoundSlot.Extra), ("Communication Error", SoundSlot.CommunicationError),
        ("Communication Done", SoundSlot.CommunicationDone),
    ];
    protected override string HelpTopic => "Watch Sounds";

    public SoundsForm(Store store) : base("Watch Sounds", 513, 362)
    {
        bool themes = store.Can.Tunes;
        var choose = Frame("Choose a Sound Theme", 18, 12, 231, 205);
        var name = Sunken(38, 34, 191, 23, choose);
        var list = ListOf(38, 66, 192, 134, Catalog.Themes.Select(t => t.Name), choose);
        var play = Frame("Play sounds from", 264, 12, 229, 205);
        var sounds = ListOf(288, 36, 183, 135, Slots.Select(s => s.Name), play);
        sounds.BackColor = Retro.Face;
        sounds.SelectedIndex = 0;
        void Play()
        {
            try { SoundPlayer.Play(SoundPlayer.Render(Catalog.LoadTheme((string)list.SelectedItem!)[Slots[sounds.SelectedIndex].Slot], 8)); }
            catch (DatalinkException e) { Retro.Error(this, e.Message); }
        }
        Btn("&Play", 328, 182, Play, 115, 25, play);
        sounds.DoubleClick += (_, _) => Play();
        list.SelectedIndexChanged += (_, _) => { name.Text = (string)list.SelectedItem!; play.Text = "Play sounds from " + name.Text; };
        list.SelectedIndex = Math.Max(0, list.Items.IndexOf(store.Theme));
        choose.Enabled = play.Enabled = themes;

        var options = Frame("Send Options", 18, 228, 231, 73);
        var send = Option("&Send Selected Watch Sounds", 34, 250, 209, options, store.SendSounds);
        Option("&Do not send Watch Sounds", 34, 274, 209, options, !store.SendSounds);
        var watch = Frame("Watch Options", 264, 228, 231, 73);
        var chime = Check("&Enable Hourly Chime", 280, 250, 205, watch, store.HourlyChime);
        var beep = Check("Enable &Button Beep", 280, 274, 205, watch, store.ButtonBeep);
        OkCancelHelp(145, 322, () =>
        {
            (store.Theme, store.SendSounds, store.HourlyChime, store.ButtonBeep) = (name.Text, send.Checked, chime.Checked, beep.Checked);
            return true;
        });
    }

    protected override void OnFormClosed(FormClosedEventArgs e) { SoundPlayer.Stop(); base.OnFormClosed(e); }
}

/// <summary>Plays watch sounds through the PC's speakers.</summary>
static class SoundPlayer
{
    static System.Media.SoundPlayer? player;

    /// <summary>Turns a sound into a WAV. Long alarms are cut to a few repeats so they can be judged quickly.</summary>
    public static byte[] Render(IEnumerable<SoundPart> parts, int maxRepeats) =>
        Tune.ToWav(parts.SelectMany(p => Enumerable.Repeat(p.Notes, Math.Clamp(p.Repeat, 1, maxRepeats)).SelectMany(n => n)));

    public static void Play(byte[] wav)
    {
        Stop();
        player = new System.Media.SoundPlayer(new MemoryStream(wav));
        player.Play();
    }

    public static void Stop() { player?.Stop(); player?.Dispose(); player = null; }
}

/// <summary>The setup wizard, also opened by File, Advanced.</summary>
sealed class WizardForm : RetroForm
{
    static readonly (WatchModel Model, string Art, string Name)[] Main =
    [
        (WatchModel.Datalink50_70, "ready-70", "Timex Data\nLink Watch"), (WatchModel.Datalink150, "ready-150", "Timex Data\nLink 150 Watch"),
        (WatchModel.Datalink150s, "ready-150s", "Timex Data\nLink 150s\nWatch"),
    ];

    readonly Store store;
    readonly List<Control> pageControls = [];
    readonly Button back, next, finish;
    WatchModel? model;
    OutputType output;
    string port;
    int spacing, page;
    protected override string HelpTopic => "Setup";

    public WizardForm(Store store) : base("Timex Data Link Setup Wizard", 564, 365)
    {
        this.store = store;
        (model, port) = (store.Device, store.Port);
        spacing = store.LineSpacing;
        // Without an adapter the original sent with the monitor.
        output = store.Device != null ? store.Output : AdapterLink.PicoPorts().Length > 0 ? OutputType.Adapter : OutputType.Monitor;
        Line(16, 316, 530);
        Btn("&Help", 201, 330, () => HelpForm.Open(this, HelpTopic));
        CancelButton = Btn("&Cancel", 273, 330, () => { DialogResult = DialogResult.Cancel; Close(); });
        back = Btn("< &Back", 344, 330, () => Go(page - 1));
        next = Btn("&Next >", 409, 330, () => { if (page == 2 && model == null) Retro.Info(this, "Please click the picture that matches your watch."); else Go(page + 1); });
        finish = Btn("&Finish", 481, 330, () =>
        {
            (store.Device, store.Output, store.Port, store.LineSpacing) = (model, output, port, spacing);
            DialogResult = DialogResult.OK;
            Close();
        });
        Go(store.Device == null ? 0 : 2);  // Advanced starts at the device, as in the original
    }

    void Go(int to)
    {
        page = to;
        foreach (var c in pageControls) { Controls.Remove(c); c.Dispose(); }
        pageControls.Clear();
        var before = Controls.Cast<Control>().ToHashSet();
        new Action[] { Welcome, CommMode, SelectDevice, RoadWarrior, SelectOutput, Confirmation }[page]();
        pageControls.AddRange(Controls.Cast<Control>().Where(c => !before.Contains(c)));
        back.Enabled = page > 0;
        next.Enabled = page < 5;
        finish.Enabled = page == 5;
        AcceptButton = page == 5 ? finish : next;
        ActiveControl = page == 5 ? finish : next;
    }

    void Heading(string title, string text)
    {
        Label(title, 16, 18, 278, 24, font: Retro.Title, format: Retro.Center).ForeColor = Retro.Navy;
        Label(text, 17, 55, 288, 84, format: Retro.Wrap);
    }

    void Art(string name) => Picture(name, 324, 16, sunken: true);

    void Welcome()
    {
        Heading("Welcome to Timex Data Link", "The Timex Data Link Watch comes in several different styles. This app sends data to it with a Timex Notebook Adapter, " +
            "a Raspberry Pi Pico that takes its place, or a CRT monitor. This wizard will guide you through selecting a watch type and an output type.");
        Art("wizard-welcome");
    }

    void CommMode()
    {
        Heading("Get into COMM MODE", "Before we select the watch type, we must get our watch into COMM MODE.  Press the watch's mode button several times to access COMM MODE.  After a few seconds, the display will switch to COMM READY.");
        Art("wizard-comm");
    }

    void SelectDevice()
    {
        Heading("Select Device Type", "To select the type of Data Link device you own, click the Communications screen that appears on your device when you put it in COMM Mode.");
        Label("Current Device:", 17, 122, 200);
        var current = Sunken(17, 139, 268, 22);
        var panel = Put(new Panel { BackColor = Retro.Face }, 324, 16, 222, 267);
        void Choose(WatchModel m) { model = m; current.Text = WatchCapabilities.For(m).Name; panel.Invalidate(true); }
        current.Text = model is { } chosen ? WatchCapabilities.For(chosen).Name : "No Device Selected";
        panel.Paint += (_, e) =>
        {
            using var teal = new SolidBrush(Retro.Teal);
            for (int i = 0; i < Main.Length; i++)
            {
                if (Main[i].Model == model) e.Graphics.FillRectangle(teal, 1, 3 + 86 * i, 220, 86);
                App.Art.Draw(e.Graphics, App.Art.Get(Main[i].Art), 100, 11 + 86 * i);
                Retro.Text(e.Graphics, Main[i].Name, Retro.Bold, new(4, 13 + 86 * i, 94, 60), Color.Black, Retro.Center);
            }
            Retro.Sunken(e.Graphics, panel.ClientRectangle);
        };
        panel.MouseClick += (_, e) => Choose(Main[Math.Clamp((e.Y - 3) / 86, 0, 2)].Model);
        Btn("&Other Devices...", 380, 287, () => { if (OtherDeviceForm.Ask(this, model) is { } m) Choose(m); }, 111);
    }

    void RoadWarrior()
    {
        Heading("Are you a Road Warrior?", "Any Timex Data Link Watch will work with your PC if you use a Timex Notebook Adapter, or a Raspberry Pi Pico with the DIY_Datalink_Adapter firmware.  Without one, you can use a CRT monitor.");
        var yes = Option("&Yes, I have an adapter or a Pico", 18, 148, 290, on: output == OutputType.Adapter);
        var no = Option("N&o, I do not have an adapter", 18, 171, 290, on: output != OutputType.Adapter);
        var other = output == OutputType.Simulated ? output : OutputType.Monitor;
        yes.CheckedChanged += (_, _) => output = yes.Checked ? OutputType.Adapter : other;
        Art("wizard-adapter");
    }

    void SelectOutput()
    {
        Heading("Select Output Type", "To transmit via a CRT monitor, click the monitor on the right. To transmit via the Timex Notebook Adapter or a Pico, click the adapter. A simulated sync only shows what would be sent.");
        var about = Label("", 17, 226, 290, 84, format: Retro.Wrap);
        var portLabel = Label("Adapter port:", 17, 142, 200);
        string[] pico = AdapterLink.PicoPorts(), ports = AdapterLink.PortNames();
        string automatic = pico.Length > 0 ? $"Automatic (Pico found on {pico[0]})" : "Automatic (no Pico found)";
        string[] values = ["", .. ports.Union(port == "" ? [] : new[] { port })];
        var combo = Combo(17, 160, 230, [automatic, .. values[1..]], Array.IndexOf(values, port));
        combo.SelectedIndexChanged += (_, _) => port = values[combo.SelectedIndex];
        Button test = null!;
        test = Btn("&Test", 17, 192, async () =>
        {
            test.Enabled = false;
            string result = output == OutputType.Monitor ? await TestMonitor() : await TestAdapter();
            if (about.IsDisposed) return;
            about.Text = result;
            test.Enabled = true;
        }, 100);

        async Task<string> TestAdapter()
        {
            string name = port != "" ? port : AdapterLink.PicoPorts().FirstOrDefault() ?? "";
            about.Text = "Looking for the adapter...";
            return name != "" && await AdapterLink.IsAdapterAsync(name) ? $"The adapter answered on {name}." : "Timex Notebook Adapter not found.\nPlease check connection to PC.";
        }

        async Task<string> TestMonitor()
        {
            try
            {
                using var link = new ScreenLink(Handle, spacing);
                await link.PrepareAsync(default);
                await link.TestAsync();
                spacing = link.Screen.Adjust;
                return "Congratulations! You are now ready to enter the world of wireless PC-to-Watch communications.";
            }
            catch (OperationCanceledException) { return "If the watch did not beep, make sure that it reads COMM READY and try another distance. Then click Test again and change the line spacing with the up and down arrow keys."; }
            catch (DatalinkException e) { return e.Message; }
            finally { Activate(); }
        }

        void ShowChoice()
        {
            portLabel.Visible = combo.Visible = output == OutputType.Adapter;
            test.Visible = output != OutputType.Simulated;
            test.Text = output == OutputType.Monitor ? "&Test" : "&Test Adapter";
            about.Text = output switch
            {
                OutputType.Monitor => "This needs a real CRT monitor. Flat screens cannot send. Test fills the screen with flashing lines, so that you can find a good position for the watch. Do not use it if flickering light can cause you seizures.",
                OutputType.Simulated => "Nothing is sent. You see what your watch would have received.",
                _ => "",
            };
        }
        ShowChoice();

        OutputType[] rows = [OutputType.Monitor, OutputType.Adapter, OutputType.Simulated];
        var panel = Put(new Panel { BackColor = Retro.Face }, 324, 16, 222, 267);
        panel.Paint += (_, e) =>
        {
            using var teal = new SolidBrush(Retro.Teal);
            e.Graphics.FillRectangle(teal, 2, 2 + 86 * Array.IndexOf(rows, output), 217, 85);
            App.Art.Draw(e.Graphics, App.Art.Get("output-crt"), 98, 10);
            App.Art.Draw(e.Graphics, App.Art.Get("output-adapter"), 98, 96);
            Retro.Text(e.Graphics, "CRT\nMonitor", Retro.Bold, new(4, 12, 92, 40), Color.Black, Retro.Center);
            Retro.Text(e.Graphics, "Notebook\nAdapter or Pico", Retro.Bold, new(4, 98, 92, 40), Color.Black, Retro.Center);
            Retro.Text(e.Graphics, "Simulated Sync\n(nothing is sent)", Retro.Bold, new(4, 204, 214, 40), Color.Black, Retro.Center);
            Retro.Sunken(e.Graphics, panel.ClientRectangle);
        };
        panel.MouseClick += (_, e) =>
        {
            output = rows[Math.Clamp((e.Y - 2) / 86, 0, 2)];
            ShowChoice();
            panel.Invalidate();
        };
    }

    void Confirmation()
    {
        Heading("Confirmation", "Your system is configured for the following options:");
        Label("Watch Type:", 17, 94, 80);
        Label(WatchCapabilities.For(model!.Value).Name, 102, 94, 210);
        Label("Output Type:", 17, 120, 80);
        Label(Store.NameOf(output), 102, 120, 210);
        Label("Port:", 17, 146, 80);
        Label(output != OutputType.Adapter ? "None" : port == "" ? "Automatic" : port, 102, 146, 210);
        Label("NOTE:  You can change these options at any time through the 'Advanced' dialog (located under the FILE menu) or on the COMM READY dialog just prior to sending.", 17, 200, 290, 60, format: Retro.Wrap);
        Art("wizard-welcome");
    }
}

sealed class OtherDeviceForm : RetroForm
{
    static readonly WatchModel[] Models = Enum.GetValues<WatchModel>();
    readonly ComboBox box;

    OtherDeviceForm(WatchModel? current) : base("Timex Data Link Setup", 353, 133)
    {
        var frame = Frame("Select Device", 14, 11, 326, 72, bold: false);
        box = Combo(29, 39, 210, Models.Select(m => WatchCapabilities.For(m).Name), Array.IndexOf(Models, current ?? WatchModel.Datalink150), frame, bold: false);
        Btn("&Device Help", 251, 37, () => HelpForm.Open(this, "Your Watch"), 75, 23, frame, bold: false);
        AcceptButton = Btn("OK", 53, 99, () => DialogResult = DialogResult.OK, 75, 23, bold: false);
        CancelButton = Btn("Cancel", 138, 99, Close, 75, 23, bold: false);
        Btn("Help", 224, 99, () => HelpForm.Open(this, "Setup"), 75, 23, bold: false);
    }

    public static WatchModel? Ask(Form owner, WatchModel? current)
    {
        using var form = new OtherDeviceForm(current);
        return form.ShowDialog(owner) == DialogResult.OK ? Models[form.box.SelectedIndex] : null;
    }
}
