using Datalink.Core.Protocol;
using Datalink.Core.Transport;
using Datalink.Core.Tunes;

namespace Datalink.App;

/// <summary>"Timex Data Link Send Data": shows what the watch must display and how the data will be sent.</summary>
sealed class SendForm : RetroForm
{
    protected override string HelpTopic => "Sending Data";

    /// <summary>The whole sending sequence: this window, the tutorial if wanted, then the transmission.</summary>
    public static void Run(RetroForm owner, Store store, Func<DateTime, WatchData> gather)
    {
        List<Packet> Build(DateTime now) => PacketBuilder.Build(store.Model, gather(now));
        try
        {
            if (Build(DateTime.Now).Count <= 3) { Retro.Info(owner, "No data to send."); return; }  // only sync, start and end
            if (TuneMayOverwriteWristApp(store, gather) && !Retro.Ask(owner, "The WristApp already in your watch and your sounds together need more memory than the watch has, " +
                "so the WristApp may stop working. You can send it again later with a shorter tune.\n\nSend anyway?")) return;
        }
        catch (DatalinkException e) { Retro.Error(owner, e.Message); return; }

        using (var form = new SendForm(store))
            if (form.ShowDialog(owner) != DialogResult.OK) return;
        store.Save();

        if (store.ShowTutorial)
            using (var tutorial = new TutorialForm(store, sending: true))
                if (tutorial.ShowDialog(owner) != DialogResult.OK) return;

        using var transmit = new TransmitForm(store, Build);
        if (transmit.ShowDialog(owner) != DialogResult.OK || store.Output == OutputType.Simulated) return;
        if (gather(DateTime.Now).WristApp is { } code) { store.WristAppOnWatch = code.Length; store.Save(); }
    }

    static bool TuneMayOverwriteWristApp(Store store, Func<DateTime, WatchData> gather) =>
        gather(DateTime.Now) is { WristApp: null, SoundTheme: { } theme } && store.WristAppOnWatch + theme.Length > Store.UserMemory;

    public static string ReadyArt(Store store) => store.Model switch { WatchModel.Datalink150 => "ready-150", WatchModel.Datalink150s => "ready-150s", _ => "ready-70" };

    SendForm(Store store) : base("Timex Data Link Send Data", 276, 250)
    {
        Picture(ReadyArt(store), 21, 18);
        Label("This EXACT message must appear on the device before continuing.", 141, 24, 125, 65, font: Retro.Plain, format: Retro.Wrap);
        var frame = Frame("", 11, 102, 255, 62, bold: false);
        Label("Send Using:", 26, 128, 68, 16, frame, Retro.Plain);
        var mode = Combo(95, 125, 161, ["Timex Notebook Adapter", "CRT Monitor", "Simulated Sync"], (int)store.Output, frame, bold: false);
        var tutorial = Check("Show Tutorial", 18, 180, 200, on: store.ShowTutorial, bold: false);
        AcceptButton = Btn("Send", 11, 213, () =>
        {
            store.Output = (OutputType)mode.SelectedIndex;
            store.ShowTutorial = tutorial.Checked;
            DialogResult = DialogResult.OK;
        }, 75, 23, bold: false);
        CancelButton = Btn("Cancel", 101, 213, Close, 75, 23, bold: false);
        Btn("Help", 191, 213, () => HelpForm.Open(this, HelpTopic), 75, 23, bold: false);
    }
}

/// <summary>Sends the data and shows progress. The simulated sync ends with a list of everything that would be sent.</summary>
sealed class TransmitForm : RetroForm
{
    readonly Store store;
    readonly Func<DateTime, List<Packet>> build;
    readonly RetroLabel status, detail;
    readonly SunkenBox gauge;
    readonly Button cancel, retry, details;
    CancellationTokenSource stop = new();
    List<Packet> packets = [];
    bool busy;
    protected override string HelpTopic => "Sending Data";

    public TransmitForm(Store store, Func<DateTime, List<Packet>> build)
        : base(Store.NameOf(store.Output) + (store.Output == OutputType.Simulated ? "" : " Transmission"), 352, 176)
    {
        (this.store, this.build) = (store, build);
        status = Label("", 16, 18, 320, 32, format: Retro.Center | Retro.Wrap);
        detail = Label("", 16, 54, 320, 30, font: Retro.Plain, format: Retro.Center | Retro.Wrap);
        gauge = Sunken(40, 90, 272, 23);
        retry = Btn("&Retry", 47, 134, () => _ = Transmit(), 80);
        details = Btn("&Details...", 136, 134, () => new PacketsForm(packets).ShowDialog(this), 80);
        cancel = Btn("&Cancel", 225, 134, Close, 80);
        CancelButton = cancel;
        Shown += (_, _) => _ = Transmit();
    }

    async Task Transmit()
    {
        busy = true;
        stop = new();
        retry.Enabled = details.Enabled = false;
        cancel.Text = "&Cancel";
        gauge.Fill = 0;
        gauge.Text = "";
        bool done = false;
        string? problem = null;
        try
        {
            status.Text = store.Output == OutputType.Adapter ? "Looking for the Timex Notebook Adapter..." : "Preparing";
            detail.Text = "";
            using IWatchLink link = store.Output switch
            {
                OutputType.Adapter => new AdapterLink(FindPort(store)),
                OutputType.Monitor => new ScreenLink(Handle, store.LineSpacing),
                _ => new SimulatedLink(),
            };
            await link.PrepareAsync(stop.Token);

            // The clock is read now and set ahead by the time that passes until the watch receives it.
            packets = build(DateTime.Now);
            packets = build(DateTime.Now + link.ClockDelay(packets));
            await link.SendAsync(packets, new Progress<SendProgress>(p => { if (busy) ShowProgress(p); }), stop.Token);
            problem = (link as ScreenLink)?.Problem;
            done = true;
        }
        catch (OperationCanceledException) { status.Text = "Transmission aborted."; detail.Text = ""; }
        catch (DatalinkException e) { status.Text = e.Message; detail.Text = "Transmission aborted."; }
        busy = false;
        if (IsDisposed) return;
        if (done)
        {
            gauge.Fill = 1;
            gauge.Text = "100%";
            status.Text = "Transmission completed.";
            detail.Text = problem ?? (store.Output != OutputType.Simulated ? "The watch should show COMM DONE, DATA OK.\nIf it shows an error, click Retry."
                : "Nothing was sent. Click Details to see what your watch would have received.");
            DialogResult = DialogResult.None;
        }
        retry.Enabled = true;
        details.Enabled = packets.Count > 0;
        cancel.Text = done ? "&OK" : "&Close";
        if (store.Output == OutputType.Monitor) Activate();
        finished = done;
    }
    bool finished;

    void ShowProgress(SendProgress p)
    {
        status.Text = p.Fraction == 0 || p.Step.StartsWith("Sync") ? "Synchronizing\nHold the watch in front of the LED" : "Sending data";
        detail.Text = p.Step;
        gauge.Fill = p.Fraction;
        gauge.Text = $"{p.Fraction:0%}";
    }

    /// <summary>The port chosen in the setup wizard, or else the Pico found by its USB ID.</summary>
    static string FindPort(Store store) => store.Port != "" ? store.Port : AdapterLink.PicoPorts().FirstOrDefault()
        ?? throw new DatalinkException("Timex Notebook Adapter not found.\nPlease check connection to PC.");

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (busy) { stop.Cancel(); e.Cancel = true; }  // stays open to show that it stopped
        else DialogResult = finished ? DialogResult.OK : DialogResult.Cancel;
        base.OnFormClosing(e);
    }
}

/// <summary>Every packet with its bytes.</summary>
sealed class PacketsForm : RetroForm
{
    public PacketsForm(List<Packet> packets) : base("Data for the Watch", 600, 420)
    {
        Label($"{packets.Count} packets, {packets.Sum(p => p.Bytes.Length)} bytes", 16, 14, 400);
        string text = SimulatedLink.Describe(packets);
        var box = Put(Retro.Use(new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.White, Text = text }, Retro.Fixed), 16, 34, 568, 336);
        box.Select(0, 0);
        Btn("&Copy", 216, 382, () => Clipboard.SetText(text), 80);
        var ok = Btn("&OK", 304, 382, Close, 80);
        AcceptButton = CancelButton = ok;
        ActiveControl = ok;
    }
}

/// <summary>
/// The tutorial. The original's text panel covered part of each picture; here the window is wider, so that text and
/// picture sit side by side.
/// </summary>
sealed class TutorialForm : RetroForm
{
    /// <summary>The lines on the pictured monitor: their heights at the left and right edge of its screen.</summary>
    static readonly (int Left, int Right)[] ScreenLines = [(94, 88), (98, 93), (102, 98), (106, 103), (110, 108), (122, 123), (126, 128), (130, 133), (134, 138), (138, 143)];
    readonly (string Title, string Art, string Text, byte[]? Sound)[] pages;
    readonly RetroLabel title, text;
    readonly Control picture;
    readonly Button back, next, sample;
    int page;

    public TutorialForm(Store store, bool sending) : base("Timex Data Link Tutorial", 590, 341)
    {
        var output = store.Output;
        var theme = Catalog.LoadTheme("");
        byte[] Sound(SoundSlot slot, int repeats) => SoundPlayer.Render(theme[slot], repeats);
        byte[] steady = SoundPlayer.Render([new([new(3, 1), new(15, 7)], 5)], 5);

        pages =
        [
            ("Setup", "tutorial-adapter", "To send data to a Timex Data Link Watch you need the Timex Notebook Adapter (shown), or a Raspberry Pi Pico that takes its place.\n\nData travels from your PC through the red LED in the adapter directly into the sensor of the watch.", null),
            ("Setup", "tutorial-connect", "Connect the adapter to your PC.\n\nAn original adapter plugs into a 9 pin serial port, as shown. A Pico plugs into any USB port.", null),
            ("Get Ready", "tutorial-watch", "Press the watch's MODE button repeatedly to enter into COMM mode. After a couple of seconds, the display will read COMM READY, and you will be ready to send data.", null),
            ("Position", "tutorial-position", "Position the LED in front of the watch. It should be more than 1/4 inch (7 mm), but no more than 2 inches (5 cm), from the watch sensor.", null),
            ("Sending Data", "tutorial-progress", "When data transmission begins, the watch will beep periodically to show that data is being received. This steady beeping (click Sample Tone) means the watch is in the right position.", steady),
            ("Sending Data", "tutorial-error", "If an error occurs, a different tone will sound (click Sample Tone) and an error message will appear on the watch.\n\n- Make sure the watch is positioned properly\n- Send again", Sound(SoundSlot.CommunicationError, 10)),
            ("Sending Data", "tutorial-done", "When all data has been received, the watch will sound one long beep (click Sample Tone) and display COMM DONE, DATA OK.\n\nPress MODE repeatedly to see the information you have just sent.", Sound(SoundSlot.CommunicationDone, 32)),
        ];
        if (output == OutputType.Monitor)
            pages =
            [
                ("Setup", "tutorial-crt-lines", "Timex Data Link technology transmits data to your watch by flashing lines on your monitor.\n\nThis needs a real CRT monitor, the kind with a glass tube. Flat screens cannot send. Move this program's window to the CRT first.\n\nThe whole screen will flicker. Do not use it if flickering light can cause you seizures.", null),
                ("Sending Data", "tutorial-crt-watch", "Press the watch's MODE button, repeatedly, to enter COMM MODE.\n\nAfter a couple of seconds, the display will read COMM READY and you will be ready to receive data.", null),
                ("Sending Data", "tutorial-crt-position", (sending ? "After clicking Finish" : "After clicking Send") + ", hold the watch 10 to 16 inches (25 to 40 centimeters) from the center of the monitor. The watch can be held at any angle, as long as the sensor is pointed toward the screen.", null),
                ("Sending Data", "tutorial-crt-position", "Immediately before transmission, a series of static, white lines will appear on the screen. This synchronization pattern helps you position the watch in front of the screen. Steady beeping (click Sample Tone) indicates the watch is in the proper position.", steady),
                ("Sending Data", "tutorial-crt-position", "Once synchronization is complete, the white lines begin to flash and data transmission begins. The watch will beep periodically, indicating data is being received. If an error occurs, a special tone (click Sample Tone), similar to a European siren, will sound and an error message will be displayed on the watch.", Sound(SoundSlot.CommunicationError, 10)),
                ("Sending Data", "tutorial-crt-watch", "When all data has been received, the watch will sound one long beep (click Sample Tone) and display COMM DONE." + (sending ? "\n\nClick Finish to send. Press ENTER to abort." : ""), Sound(SoundSlot.CommunicationDone, 32)),
            ];
        else if (sending)
            pages = [.. pages, ("Ready to Send", "tutorial-position", "Click Finish and the adapter will transmit to your watch.\n\nNOTE: You will have at least 5 to 6 seconds to place the watch in the correct position.", null)];

        title = Label("", 35, 29, 215, 21, font: Retro.Heading, format: Retro.Center);
        text = Label("", 35, 55, 222, 235, font: Retro.Body, format: Retro.Wrap);
        picture = Put(new PictureBox { BackColor = Retro.Face }, 277, 31, 279, 251);
        bool crt = output == OutputType.Monitor;
        int flashing = 0;
        picture.Paint += (_, e) =>
        {
            Art.Draw(e.Graphics, Art.Get(pages[page].Art), 1, 1);
            if (crt && page is (1 or 5)) Art.Draw(e.Graphics, Art.Get(page == 1 ? SendForm.ReadyArt(store) : "lcd-done"), 71, 11);
            if (crt && page is (3 or 4))
                for (int i = 0; i < ScreenLines.Length; i++)
                    if (page == 3 || (flashing >> i & 1) == 0) e.Graphics.DrawLine(Pens.White, 108, 1 + ScreenLines[i].Left, 178, 1 + ScreenLines[i].Right);
            Retro.Sunken(e.Graphics, picture.ClientRectangle);
        };
        var timer = new System.Windows.Forms.Timer { Interval = 150, Enabled = crt };
        timer.Tick += (_, _) => { if (page == 4) { flashing = Random.Shared.Next(1024); picture.Invalidate(); } };
        Disposed += (_, _) => timer.Dispose();
        sample = Btn("&Sample Tone", 57, 304, () => SoundPlayer.Play(pages[page].Sound!), 87, 23, bold: false);
        CancelButton = Btn("&Cancel", 249, 304, () => { DialogResult = DialogResult.Cancel; Close(); }, 75, 23, bold: false);
        back = Btn("< &Back", 333, 304, () => Go(page - 1), 75, 23, bold: false);
        next = Btn("&Next >", 408, 304, () => Go(page + 1), 75, 23, bold: false);
        Btn("&Finish", 492, 304, () => { DialogResult = DialogResult.OK; Close(); }, 75, 23, bold: false);
        Frame("", 15, 12, 562, 304);
        Go(0);
    }

    void Go(int to)
    {
        SoundPlayer.Stop();
        page = to;
        title.Text = pages[page].Title;
        text.Text = pages[page].Text;
        back.Enabled = page > 0;
        next.Enabled = page < pages.Length - 1;
        sample.Visible = pages[page].Sound != null;
        picture.Invalidate();
        if (next.Enabled) ActiveControl = next;
    }

    protected override void OnFormClosed(FormClosedEventArgs e) { SoundPlayer.Stop(); base.OnFormClosed(e); }
}
