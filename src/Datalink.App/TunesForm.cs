using System.ComponentModel;
using System.Diagnostics;
using Datalink.Core.Protocol;
using Datalink.Core.Tunes;

namespace Datalink.App;

/// <summary>
/// Play Tunes, the one addition to the original: a small melody creator. It offers only what the watch can do: its 14
/// tones, one at a time, 1 to 15 steps long, and it counts the bytes the tune takes in the watch's memory.
/// </summary>
sealed class TunesForm : RetroForm
{
    readonly Store store;
    readonly List<SavedTune> tunes;
    readonly ListBox list;
    readonly TextBox name;
    readonly MelodyRoll roll;
    readonly Spinner length, repeat;
    readonly SunkenBox memory;
    readonly RetroLabel info;
    readonly CheckBox[] slots;
    readonly Button delete;
    bool loading;
    int current = -1;
    protected override string HelpTopic => "Play Tunes";

    public TunesForm(Store store) : base("Play Tunes", 696, 512)
    {
        this.store = store;
        tunes = store.Tunes?.Select(t => new SavedTune { Name = t.Name, Notes = t.Notes }).ToList()
            ?? [.. TuneLibrary.StarterTunes().Select(t => SavedTune.From(t.Name, t.Notes))];

        var melody = Frame("Melody", 16, 10, 664, 268);
        roll = Put(new MelodyRoll(), 28, 30, 640, MelodyRoll.FullHeight, melody);
        info = Label("", 28, 256, 640, 14, melody, Retro.Plain);

        var choose = Frame("Choose a Tune", 16, 284, 216, 178);
        name = Entry("", 28, 304, 192, choose);
        name.MaxLength = 24;
        list = ListOf(28, 330, 192, 92, tunes.Select(t => t.Name), choose);
        Btn("&New", 28, 428, NewTune, 60, 23, choose);
        delete = Btn("De&lete", 92, 428, DeleteTune, 60, 23, choose);
        Btn("I&mport...", 156, 428, ImportTune, 64, 23, choose);

        var note = Frame("Notes", 244, 284, 196, 92);
        Label("Note length:", 256, 308, 80, 14, note);
        length = Spin(338, 303, 46, 2, 1, 15, note);
        Label("steps", 390, 308, 44, 14, note);
        Btn("&Play", 256, 338, Play, 82, 25, note);
        Btn("S&top", 346, 338, StopPlaying, 82, 25, note);
        length.Changed += () => roll.NewLength = length.Value;
        roll.NewLength = length.Value;

        var space = Frame("Memory for Sounds", 244, 384, 196, 78);
        memory = Sunken(256, 404, 172, 23, space);
        memory.Fill = 0;
        memoryText = Label("", 256, 432, 176, 26, space, Retro.Plain, Retro.Wrap);

        var use = Frame("Use This Tune For", 452, 284, 228, 92);
        (string Text, SoundSlot Slot)[] choices = [("&Alarms", SoundSlot.AlarmBeep), ("Appoint&ments", SoundSlot.AppointmentBeep), ("Hourly C&hime", SoundSlot.HourlyChime), ("Data Recei&ved", SoundSlot.CommunicationDone)];
        slots = [.. choices.Select((c, i) =>
        {
            var box = Check(c.Text, 464 + 104 * (i / 2), 304 + 20 * (i % 2), i < 2 ? 103 : 110, use, store.Tunes == null ? i == 0 : store.TuneSlots.Contains(c.Slot));
            box.Tag = c.Slot;
            box.CheckedChanged += (_, _) => ShowMemory();
            return box;
        })];
        Label("Repeat", 464, 350, 46, 14, use);
        repeat = Spin(512, 345, 46, store.TuneRepeat, 1, 99, use);
        Label("times", 564, 350, 60, 14, use);

        var options = Frame("Send Options", 452, 384, 228, 78);
        var send = Option("&Send Selected Tune", 464, 404, 200, options, store.SendTune);
        var dont = Option("&Do not send a Tune", 464, 428, 200, options, !store.SendTune);
        OkCancelHelp(234, 476, () => Save(send.Checked));

        roll.Changed += () => { if (current >= 0) tunes[current].Notes = SavedTune.From("", roll.Notes).Notes; ShowMemory(); };
        roll.Hint += text => info.Text = text;
        name.TextChanged += (_, _) =>
        {
            if (loading || current < 0) return;
            loading = true;
            tunes[current].Name = name.Text;
            list.Items[current] = name.Text;
            loading = false;
        };
        list.SelectedIndexChanged += (_, _) => { if (!loading) Select(list.SelectedIndex); };
        if (tunes.Count == 0) NewTune(); else Select(Math.Max(0, tunes.FindIndex(t => t.Name == store.Tune)));
        info.Text = MelodyRoll.Usage;
        ActiveControl = roll;
    }
    readonly RetroLabel memoryText;

    void Select(int index)
    {
        if (index < 0) return;
        loading = true;
        StopPlaying();
        current = index;
        list.SelectedIndex = index;
        name.Text = tunes[index].Name;
        roll.Load(tunes[index].ToTune().Notes);
        loading = false;
        ShowMemory();
    }

    void AddTune(string wanted, IReadOnlyList<Note> notes)
    {
        string unique = wanted;
        for (int n = 2; tunes.Any(t => t.Name == unique); n++) unique = $"{wanted} {n}";
        tunes.Add(SavedTune.From(unique, notes));
        list.Items.Add(unique);
        Select(tunes.Count - 1);
    }

    void NewTune() { AddTune("New Tune", []); name.Focus(); name.SelectAll(); }

    void DeleteTune()
    {
        if (current < 0 || roll.Notes.Count > 0 && !Retro.Ask(this, $"Delete the tune \"{name.Text}\"?")) return;
        int index = current;
        tunes.RemoveAt(index);
        loading = true;
        list.Items.RemoveAt(index);
        loading = false;
        if (tunes.Count == 0) AddTune("New Tune", []); else Select(Math.Min(index, tunes.Count - 1));
    }

    void ImportTune()
    {
        using var form = new RingtoneForm();
        if (form.ShowDialog(this) != DialogResult.OK || form.Result is not { } tune) return;
        AddTune(tune.Name == "" ? "Ringtone" : tune.Name, tune.Notes);
        info.Text = $"Imported. On average the notes are {tune.AverageError:0.0} semitones off, as the watch only has C, D, F and G#.";
    }

    void Play()
    {
        if (roll.Notes.Count == 0) return;
        SoundPlayer.Play(Tune.ToWav(roll.Notes));
        roll.StartCursor();
    }

    void StopPlaying() { SoundPlayer.Stop(); roll.StopCursor(); }

    IEnumerable<SoundSlot> Chosen => slots.Where(s => s.Checked).Select(s => (SoundSlot)s.Tag!);

    /// <summary>Room for sounds: one theme may be 255 bytes, and it shares memory with the WristApp being sent.</summary>
    int Room
    {
        get
        {
            int app = store.SendWristApp && store.Can.WristApps && Catalog.WristApp(store.WristApp) is { } a ? a.CodeFor(store.Model, store.WristAppText).Length : 0;
            return Math.Min(SoundTheme.MaxBytes, Store.UserMemory - app);
        }
    }

    int Used()
    {
        var theme = Catalog.LoadTheme(store.Theme);
        if (roll.Notes.Count > 0) new Tune("", roll.Notes).ApplyTo(theme, Chosen, repeat.Value);
        return theme.Size;
    }

    void ShowMemory()
    {
        int used = Used(), room = Room;
        memory.Fill = (double)used / room;
        memory.Text = $"{Math.Ceiling(100.0 * used / room)}%";
        double seconds = roll.Notes.Sum(n => n.Steps) * WatchTone.StepMilliseconds / 1000.0;
        memoryText.Text = $"{used} of {room} bytes{(room < SoundTheme.MaxBytes ? $" (WristApp: {Store.UserMemory - room})" : "")}\n{roll.Notes.Count(n => !n.IsRest)} notes, {seconds:0.0} seconds";
    }

    bool Save(bool send)
    {
        if (send)
        {
            string? problem = roll.Notes.Count == 0 ? "The tune has no notes." : !Chosen.Any() ? "Choose what the tune should be used for."
                : Used() > Room ? $"The tune is too long: the sounds need {Used()} bytes and there is room for {Room}.\n\nRemove some notes{(Room < SoundTheme.MaxBytes ? ", or choose a smaller WristApp" : "")}." : null;
            if (problem != null) { Retro.Error(this, problem); return false; }
        }
        if (tunes.GroupBy(t => t.Name).FirstOrDefault(g => g.Count() > 1 || g.Key.Trim() == "") is { } same)
        {
            Retro.Error(this, same.Key.Trim() == "" ? "Please give every tune a name." : $"Two tunes are called \"{same.Key}\". Please rename one.");
            return false;
        }
        (store.Tunes, store.Tune, store.SendTune, store.TuneRepeat, store.TuneSlots) = (tunes, name.Text, send, repeat.Value, [.. Chosen]);
        return true;
    }

    protected override void OnFormClosed(FormClosedEventArgs e) { SoundPlayer.Stop(); base.OnFormClosed(e); }
}

/// <summary>
/// The note grid: time runs to the right, one row for each of the watch's tones, with piano keys on the left.
/// Draw a note with the left button, drag it to move it, and remove it with the right button.
/// </summary>
sealed class MelodyRoll : Control
{
    public const string Usage = "Click to add a note; drag right to make it longer. Drag a note to move it. Right-click to remove it. Click a key to hear it.";
    const int KeyWidth = 46, RowHeight = 14, StepWidth = 10, RulerHeight = 8, MaxSteps = 960;
    public const int FullHeight = RulerHeight + 14 * RowHeight + 1 + 17;
    static readonly WatchTone[] tones = [.. WatchTone.All.Reverse()];  // highest at the top

    sealed class Cell { public int Start, Length, Row; public int End => Start + Length; }

    readonly List<Cell> cells = [];
    readonly HScrollBar scroll = new() { Maximum = MaxSteps, SmallChange = 4 };
    readonly System.Windows.Forms.Timer cursorTimer = new() { Interval = 30 };
    readonly Stopwatch playing = new();
    Cell? selected;
    (int X, int Start, int Row)? moving;
    bool stretching;
    int keyDown = -1;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public int NewLength { get; set; } = 2;
    public IReadOnlyList<Note> Notes { get; private set; } = [];
    public event Action? Changed;
    public event Action<string>? Hint;

    public MelodyRoll()
    {
        DoubleBuffered = true;
        BackColor = Color.White;
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        Controls.Add(scroll);
        scroll.Scroll += (_, _) => Invalidate();
        scroll.ValueChanged += (_, _) => Invalidate();
        cursorTimer.Tick += (_, _) => MoveCursor();
        Disposed += (_, _) => cursorTimer.Dispose();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        scroll.SetBounds(KeyWidth, Height - 17, Width - KeyWidth, 17);
        scroll.LargeChange = Math.Max(1, VisibleSteps);
        base.OnLayout(e);
    }

    int VisibleSteps => (Width - KeyWidth - 1) / StepWidth;
    int XOf(int step) => KeyWidth + (step - scroll.Value) * StepWidth;
    int StepAt(int x) => Math.Max(0, (int)Math.Floor((x - KeyWidth) / (double)StepWidth) + scroll.Value);
    static int RowAt(int y) => Math.Clamp((y - RulerHeight) / RowHeight, 0, 13);
    Cell? CellAt(int step, int row) => cells.Find(c => c.Row == row && step >= c.Start && step < c.End);

    // ---- conversion between the grid and the watch's list of notes ----

    public void Load(IReadOnlyList<Note> notes)
    {
        cells.Clear();
        int at = 0;
        foreach (var n in notes)
        {
            int row = Array.FindIndex(tones, t => t.Code == n.Code);
            if (row >= 0) cells.Add(new() { Start = at, Length = n.Steps, Row = row });
            at += n.Steps;
        }
        selected = null;
        scroll.Value = 0;
        Notes = notes;
        Invalidate();
    }

    /// <summary>The grid as notes, with rests of at most 15 steps in the gaps.</summary>
    void Update(bool notify = true)
    {
        cells.Sort((a, b) => a.Start - b.Start);
        var notes = new List<Note>();
        int at = 0;
        foreach (var c in cells)
        {
            for (int gap = c.Start - at; gap > 0; gap -= 15) notes.Add(new(WatchTone.Rest, Math.Min(15, gap)));
            notes.Add(new(tones[c.Row].Code, c.Length));
            at = c.End;
        }
        Notes = notes;
        Invalidate();
        if (notify) Changed?.Invoke();
    }

    /// <summary>The watch plays one tone at a time, so a placed note pushes aside whatever it covers.</summary>
    void MakeRoom(Cell kept)
    {
        foreach (var c in cells.ToList())
        {
            if (c == kept || c.End <= kept.Start || c.Start >= kept.End) continue;
            if (c.Start < kept.Start) c.Length = kept.Start - c.Start;
            else if (c.End > kept.End) { c.Length = c.End - kept.End; c.Start = kept.End; }
            else cells.Remove(c);
        }
    }

    // ---- mouse and keyboard ----

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        int row = RowAt(e.Y), step = StepAt(e.X);
        if (e.X < KeyWidth) { keyDown = row; Sound(row, 4); Invalidate(); return; }
        var hit = CellAt(step, row) ?? cells.Find(c => step >= c.Start && step < c.End && e.Button == MouseButtons.Right);
        if (e.Button == MouseButtons.Right)
        {
            if (hit != null) { cells.Remove(hit); if (selected == hit) selected = null; Update(); }
            return;
        }
        if (e.Button != MouseButtons.Left || step >= MaxSteps) return;
        if (hit != null)
        {
            selected = hit;
            // The right-hand end of a longer note stretches it; the rest moves it.
            if (hit.Length > 1 && e.X >= XOf(hit.End) - 4) stretching = true; else moving = (e.X, hit.Start, hit.Row);
        }
        else
        {
            selected = new() { Start = step, Length = Math.Min(NewLength, MaxSteps - step), Row = row };
            cells.Add(selected);
            MakeRoom(selected);
            stretching = true;
            Update();
        }
        Sound(row, selected.Length);
        Describe(row, step);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int row = RowAt(e.Y), step = StepAt(e.X);
        Describe(row, e.X < KeyWidth ? -1 : step);
        if (selected == null) return;
        if (stretching && step >= selected.Start + selected.Length || stretching && step < selected.End - 1 && step >= selected.Start + NewLength - 1)
        {
            selected.Length = Math.Clamp(step - selected.Start + 1, 1, 15);
            MakeRoom(selected);
            Update();
        }
        else if (moving is { } from)
        {
            int start = Math.Clamp(from.Start + (int)Math.Round((e.X - from.X) / (double)StepWidth), 0, MaxSteps - selected.Length);
            if (start == selected.Start && row == selected.Row) return;
            if (row != selected.Row) Sound(row, 2);
            // Other notes are only pushed aside when the note is let go.
            (selected.Start, selected.Row) = (start, row);
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (moving != null && selected != null) { MakeRoom(selected); Update(); }
        (moving, stretching, keyDown) = (null, false, -1);
        Invalidate();
    }

    protected override bool IsInputKey(Keys key) => (key & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(key);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (selected == null)
        {
            if (cells.Count > 0 && e.KeyCode is Keys.Left or Keys.Right) { selected = cells[0]; Invalidate(); }
            return;
        }
        int index = cells.IndexOf(selected);
        switch (e.KeyCode)
        {
            case Keys.Delete: cells.Remove(selected); selected = cells.Count == 0 ? null : cells[Math.Min(index, cells.Count - 1)]; break;
            case Keys.Up or Keys.Down:
                selected.Row = Math.Clamp(selected.Row + (e.KeyCode == Keys.Up ? -1 : 1), 0, 13);
                Sound(selected.Row, selected.Length);
                break;
            case Keys.Left or Keys.Right when e.Shift: selected.Length = Math.Clamp(selected.Length + (e.KeyCode == Keys.Right ? 1 : -1), 1, 15); MakeRoom(selected); break;
            case Keys.Left or Keys.Right when e.Control: selected.Start = Math.Clamp(selected.Start + (e.KeyCode == Keys.Right ? 1 : -1), 0, MaxSteps - selected.Length); MakeRoom(selected); break;
            case Keys.Left or Keys.Right: selected = cells[Math.Clamp(index + (e.KeyCode == Keys.Right ? 1 : -1), 0, cells.Count - 1)]; Invalidate(); return;
            default: return;
        }
        e.Handled = true;
        Update();
    }

    static void Sound(int row, int steps) => SoundPlayer.Play(Tune.ToWav([new(tones[row].Code, steps)]));

    void Describe(int row, int step)
    {
        var tone = tones[row];
        Hint?.Invoke(step < 0 ? $"{tone.Name}, about {tone.Frequency} Hz. Click to hear it." :
            CellAt(step, row) is { } c ? $"{tone.Name}, {c.Length} step{(c.Length == 1 ? "" : "s")}. Drag to move, drag its right end to change the length, right-click to remove." : Usage);
    }

    // ---- playing ----

    public void StartCursor() { playing.Restart(); scroll.Value = 0; cursorTimer.Start(); }
    public void StopCursor() { playing.Reset(); cursorTimer.Stop(); Invalidate(); }

    void MoveCursor()
    {
        int step = (int)(playing.ElapsedMilliseconds / WatchTone.StepMilliseconds);
        if (step >= Notes.Sum(n => n.Steps)) { StopCursor(); return; }
        if (step >= scroll.Value + VisibleSteps) scroll.Value = Math.Min(step, MaxSteps - VisibleSteps);
        Invalidate();
    }

    // ---- drawing ----

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int bottom = RulerHeight + 14 * RowHeight;
        using var face = new SolidBrush(Retro.Face);
        using var pale = new SolidBrush(Color.FromArgb(232, 232, 232));
        using var grid = new Pen(Retro.Face);

        for (int r = 0; r < 14; r++)
        {
            int y = RulerHeight + r * RowHeight;
            if (tones[r].Name.Contains('#')) g.FillRectangle(pale, KeyWidth, y, Width, RowHeight);
            g.DrawLine(grid, KeyWidth, y + RowHeight - 1, Width, y + RowHeight - 1);
        }
        for (int s = scroll.Value; s <= scroll.Value + VisibleSteps + 1; s++)
            g.DrawLine(s % 8 == 0 ? Pens.Gray : grid, XOf(s), RulerHeight, XOf(s), bottom - 1);

        foreach (var c in cells.Where(c => c != selected).Append(selected).OfType<Cell>()) PaintNote(g, c);
        if (playing.IsRunning) g.FillRectangle(Brushes.Red, XOf((int)(playing.ElapsedMilliseconds / WatchTone.StepMilliseconds)), RulerHeight, 2, bottom - RulerHeight);

        g.FillRectangle(face, 0, 0, Width, RulerHeight);
        for (int s = scroll.Value; s <= scroll.Value + VisibleSteps; s++) if (s % 8 == 0) g.FillRectangle(Brushes.Black, XOf(s), 3, 1, 4);
        g.DrawLine(Pens.Black, 0, RulerHeight - 1, Width, RulerHeight - 1);
        g.DrawLine(Pens.Black, 0, bottom, Width, bottom);
        g.FillRectangle(face, 0, bottom + 1, KeyWidth, 17);
        for (int r = 0; r < 14; r++) PaintKey(g, r);
        if (Focused) ControlPaint.DrawFocusRectangle(g, new(KeyWidth + 1, RulerHeight, Width - KeyWidth - 2, bottom - RulerHeight), Color.Black, Color.White);
    }

    /// <summary>A small raised teal block; the selected one is navy.</summary>
    void PaintNote(Graphics g, Cell c)
    {
        var r = new Rectangle(XOf(c.Start), RulerHeight + c.Row * RowHeight, c.Length * StepWidth, RowHeight - 1);
        if (r.Right < KeyWidth) return;
        using var fill = new SolidBrush(c == selected ? Retro.Navy : Retro.Teal);
        g.FillRectangle(fill, r);
        g.DrawLine(Pens.White, r.X + 1, r.Y + 1, r.Right - 2, r.Y + 1);
        g.DrawLine(Pens.White, r.X + 1, r.Y + 1, r.X + 1, r.Bottom - 2);
        g.DrawRectangle(Pens.Black, r.X, r.Y, r.Width - 1, r.Height - 1);
    }

    /// <summary>White keys for C, D and F, black ones for G#, with the note's name.</summary>
    void PaintKey(Graphics g, int row)
    {
        bool black = tones[row].Name.Contains('#'), down = row == keyDown;
        var r = new Rectangle(0, RulerHeight + row * RowHeight, KeyWidth, RowHeight);
        g.FillRectangle(black ? Brushes.Black : Brushes.White, r);
        g.DrawLine(black ? Pens.Gray : Pens.Silver, r.X, r.Bottom - 2, r.Right - 2, r.Bottom - 2);
        g.DrawLine(Pens.Black, r.X, r.Bottom - 1, r.Right - 1, r.Bottom - 1);
        g.DrawLine(Pens.Black, r.Right - 1, r.Y, r.Right - 1, r.Bottom - 1);
        Retro.Text(g, tones[row].Name, Retro.Bold, new(r.X, r.Y, r.Width - 8, r.Height - 1), down ? Color.Red : black ? Color.White : Color.Black, Retro.Middle | Retro.Right);
    }

    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
}

/// <summary>Imports a ringtone in the RTTTL text format that old phones used; many are found on the web.</summary>
sealed class RingtoneForm : RetroForm
{
    public Tune? Result { get; private set; }
    protected override string HelpTopic => "Play Tunes";

    public RingtoneForm() : base("Import Ringtone", 420, 210)
    {
        Label("Paste a ringtone in RTTTL format, for example:", 16, 14, 380);
        Label("Charge:d=8,o=5,b=160:c,f,a,4c6,a,2c6", 16, 32, 380, font: Retro.Plain);
        var box = Put(Retro.Use(new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical }, Retro.Plain), 16, 52, 388, 80);
        Label("The watch only has the notes C, D, F and G#. The tune is moved to the key that fits best, and other notes become the nearest one.", 16, 138, 388, 28, font: Retro.Plain, format: Retro.Wrap);
        AcceptButton = Btn("&OK", 137, 174, () =>
        {
            try { Result = Tune.FromRtttl(box.Text); DialogResult = DialogResult.OK; }
            catch (DatalinkException e) { Retro.Error(this, e.Message); }
        });
        CancelButton = Btn("&Cancel", 219, 174, Close);
        ActiveControl = box;
    }
}
