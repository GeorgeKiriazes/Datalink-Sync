using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Datalink.App;

/// <summary>
/// The Windows 95 look. The original uses the bitmap font "MS Sans Serif", which modern .NET drawing cannot show, so
/// text is drawn with Windows' own older functions and standard controls are told to use the font directly.
/// </summary>
static class Retro
{
    public static readonly Color Face = Color.FromArgb(192, 192, 192), Shadow = Color.FromArgb(128, 128, 128),
        Teal = Color.FromArgb(0, 128, 128), Navy = Color.FromArgb(0, 0, 128), Selection = Color.FromArgb(0, 120, 215);

    public static readonly IntPtr Bold = Font("MS Sans Serif", 11, true), Plain = Font("MS Sans Serif", 11, false),
        Title = Font("Arial", 17, false), Heading = Font("Arial", 17, true), Body = Font("Arial", 15, false),
        Fixed = Font("Fixedsys", 15, false);

    static IntPtr Font(string name, int pixels, bool bold) =>
        CreateFont(-pixels, 0, 0, 0, bold ? 700 : 400, 0, 0, 0, 1, 0, 0, 3 /* not smoothed */, 0, name);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr CreateFont(int height, int width, int escapement, int orientation, int weight, uint italic,
        uint underline, uint strike, uint charset, uint outPrecision, uint clip, uint quality, uint pitch, string face);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern int SetBkMode(IntPtr dc, int mode);
    [DllImport("gdi32.dll")] static extern int SetTextColor(IntPtr dc, int color);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int DrawText(IntPtr dc, string s, int n, ref RECT r, uint format);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    struct RECT { public int Left, Top, Right, Bottom; }

    // Text positions, to be combined with |
    public const uint Left = 0, Center = 1, Right = 2, Middle = 0x24 /* centred on one line */, Wrap = 0x10, Literal = 0x800 /* "&" is just a character */;

    public static void Text(Graphics g, string s, IntPtr font, Rectangle r, Color color, uint format = Left)
    {
        IntPtr dc = g.GetHdc();
        try
        {
            IntPtr old = SelectObject(dc, font);
            SetBkMode(dc, 1);
            SetTextColor(dc, ColorTranslator.ToWin32(color));
            var rect = new RECT { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom };
            DrawText(dc, s, s.Length, ref rect, format);
            SelectObject(dc, old);
        }
        finally { g.ReleaseHdc(dc); }
    }

    public static Size Measure(string s, IntPtr font, int width = 10000)
    {
        using var g = Graphics.FromHwnd(IntPtr.Zero);
        IntPtr dc = g.GetHdc();
        IntPtr old = SelectObject(dc, font);
        var rect = new RECT { Right = width };
        DrawText(dc, s, s.Length, ref rect, 0x400 /* only measure */ | Wrap);
        SelectObject(dc, old);
        g.ReleaseHdc(dc);
        return new(rect.Right, rect.Bottom);
    }

    /// <summary>Makes a standard Windows control use one of the fonts above.</summary>
    public static T Use<T>(T control, IntPtr font) where T : Control
    {
        void Set() => SendMessage(control.Handle, 0x30 /* WM_SETFONT */, font, 1);
        control.HandleCreated += (_, _) => Set();
        if (control.IsHandleCreated) Set();
        return control;
    }

    /// <summary>A sunken line around an area, as on the original's panels.</summary>
    public static void Sunken(Graphics g, Rectangle r)
    {
        g.DrawLine(Pens.White, r.Right - 1, r.Top, r.Right - 1, r.Bottom - 1);
        g.DrawLine(Pens.White, r.Left, r.Bottom - 1, r.Right - 1, r.Bottom - 1);
        g.DrawLine(Pens.Gray, r.Left, r.Top, r.Right - 2, r.Top);
        g.DrawLine(Pens.Gray, r.Left, r.Top, r.Left, r.Bottom - 2);
    }

    /// <summary>The main window's buttons: black outline, two pixels of light and shadow.</summary>
    public static void Raised(Graphics g, Rectangle r, bool down = false)
    {
        using var face = new SolidBrush(Face);
        g.FillRectangle(face, r);
        for (int i = 1; i <= (down ? 1 : 2); i++)
        {
            var light = down ? Pens.Gray : Pens.White;
            g.DrawLine(light, r.Left + i, r.Top + i, r.Right - 2 - i, r.Top + i);
            g.DrawLine(light, r.Left + i, r.Top + i, r.Left + i, r.Bottom - 2 - i);
            if (down) continue;
            g.DrawLine(Pens.Gray, r.Right - 1 - i, r.Top + i, r.Right - 1 - i, r.Bottom - 1 - i);
            g.DrawLine(Pens.Gray, r.Left + i, r.Bottom - 1 - i, r.Right - 1 - i, r.Bottom - 1 - i);
        }
        // The outline leaves out the four corner pixels.
        g.DrawLine(Pens.Black, r.Left + 1, r.Top, r.Right - 2, r.Top);
        g.DrawLine(Pens.Black, r.Left + 1, r.Bottom - 1, r.Right - 2, r.Bottom - 1);
        g.DrawLine(Pens.Black, r.Left, r.Top + 1, r.Left, r.Bottom - 2);
        g.DrawLine(Pens.Black, r.Right - 1, r.Top + 1, r.Right - 1, r.Bottom - 2);
    }

    public static bool Ask(IWin32Window? owner, string text) =>
        MessageBox.Show(owner, text, "Timex Data Link", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
    public static void Error(IWin32Window? owner, string text) =>
        MessageBox.Show(owner, text, "Timex Data Link", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
    public static void Info(IWin32Window? owner, string text) =>
        MessageBox.Show(owner, text, "Timex Data Link", MessageBoxButtons.OK, MessageBoxIcon.Information);
}

/// <summary>Text in one of the original's fonts. "&amp;" underlines a letter.</summary>
class RetroLabel : Control
{
    readonly IntPtr font;
    readonly uint format;

    public RetroLabel(string text, IntPtr font, uint format = Retro.Left)
    {
        (this.font, this.format) = (font, format);
        SetStyle(ControlStyles.Selectable, false);
        DoubleBuffered = true;
        BackColor = Retro.Face;
        ForeColor = Color.Black;
        Text = text;
    }

    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    protected override void OnPaint(PaintEventArgs e) =>
        Retro.Text(e.Graphics, Text, font, ClientRectangle, Enabled ? ForeColor : Retro.Shadow, format);
}

/// <summary>A sunken grey box showing a value, such as the chosen sound theme or the memory gauge.</summary>
class SunkenBox(string text = "") : RetroLabel(text, Retro.Bold)
{
    /// <summary>0 to 1 fills the box with teal like the memory gauge; negative shows text only.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double Fill { get => fill; set { fill = value; Invalidate(); } }
    double fill = -1;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var inside = Rectangle.Inflate(ClientRectangle, -1, -1);
        if (fill < 0)
            Retro.Text(g, Text, Retro.Bold, new(inside.X + 3, inside.Y, inside.Width - 4, inside.Height), ForeColor, Retro.Middle | Retro.Literal);
        else
        {
            Retro.Text(g, Text, Retro.Bold, inside, Color.Black, Retro.Middle | Retro.Center);
            // The text turns white where the bar covers it. A full gauge turns dark red.
            int bar = fill == 0 ? 0 : Math.Clamp((int)Math.Round(inside.Width * fill), 1, inside.Width);
            if (bar > 0)
            {
                using var part = new Bitmap(inside.Width, inside.Height);
                using (var p = Graphics.FromImage(part))
                {
                    p.Clear(fill > 1 ? Color.Maroon : Retro.Teal);
                    Retro.Text(p, Text, Retro.Bold, new(0, 0, inside.Width, inside.Height), Color.White, Retro.Middle | Retro.Center);
                }
                g.DrawImage(part, new Rectangle(inside.X, inside.Y, bar, inside.Height), 0, 0, bar, inside.Height, GraphicsUnit.Pixel);
            }
        }
        Retro.Sunken(g, ClientRectangle);
    }
}

/// <summary>A large button with a picture, as on the main window.</summary>
class PictureButton : Button
{
    readonly string art;
    readonly bool large;
    bool down;

    /// <summary>Shown at the right, such as "(3)".</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Count { get => count; set { count = value; Invalidate(); } }
    string count = "";

    /// <param name="large">The Send button: centred text with a dotted focus line around it.</param>
    public PictureButton(string text, string art, bool large = false)
    {
        (Text, this.art, this.large) = (text, art, large);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        MouseDown += (_, _) => { down = true; Invalidate(); };
        MouseUp += (_, _) => { down = false; Invalidate(); };
        GotFocus += (_, _) => Invalidate();
        LostFocus += (_, _) => Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Retro.Face);
        Retro.Raised(g, ClientRectangle, down);
        int push = down ? 1 : 0;
        var picture = Art.Get(art);
        Art.Draw(g, picture, 10 + push, (Height - picture.Height) / 2 + push);
        var text = large ? new Rectangle(46 + push, 7 + push, Width - 54, Height - 13) : new Rectangle(57 + push, push, Width - 69, Height);
        var color = Enabled ? Color.Black : Retro.Shadow;
        Retro.Text(g, Text, Retro.Bold, text, color, Retro.Middle | (large ? Retro.Center : 0));
        Retro.Text(g, Count, Retro.Bold, text, color, Retro.Middle | Retro.Right);
        if (Focused) ControlPaint.DrawFocusRectangle(g, large ? text : Rectangle.Inflate(text, 3, -9), Color.Black, Retro.Face);
    }
}

/// <summary>The base for every window: grey, fixed size, with short helpers that place controls by pixel position.</summary>
class RetroForm : Form
{
    public RetroForm(string title, int width, int height)
    {
        Text = title;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Retro.Face;
        ClientSize = new(width, height);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        Icon = Program.AppIcon;
        KeyPreview = true;
    }

    /// <summary>The help page F1 opens.</summary>
    protected virtual string HelpTopic => "Overview";

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F1) HelpForm.Open(this, HelpTopic);
        base.OnKeyDown(e);
    }

    /// <summary>Positions are always measured from the window, even for controls inside a frame.</summary>
    protected T Put<T>(T control, int x, int y, int w, int h, Control? parent = null) where T : Control
    {
        control.SetBounds(x - (parent?.Left ?? 0), y - (parent?.Top ?? 0), w, h);
        (parent ?? this).Controls.Add(control);
        if (control is GroupBox) control.SendToBack(); else control.BringToFront();
        return control;
    }

    protected Button Btn(string text, int x, int y, Action click, int w = 65, int h = 25, Control? parent = null, bool bold = true)
    {
        var b = Retro.Use(new Button { Text = text, FlatStyle = FlatStyle.System }, bold ? Retro.Bold : Retro.Plain);
        b.Click += (_, _) => click();
        return Put(b, x, y, w, h, parent);
    }

    protected GroupBox Frame(string text, int x, int y, int w, int h, bool bold = true) =>
        Put(Retro.Use(new GroupBox { Text = text, FlatStyle = FlatStyle.System, BackColor = Retro.Face }, bold ? Retro.Bold : Retro.Plain), x, y, w, h);

    protected RadioButton Option(string text, int x, int y, int w, Control? parent = null, bool on = false) =>
        Put(Retro.Use(new RadioButton { Text = text, FlatStyle = FlatStyle.System, Checked = on, BackColor = Retro.Face }, Retro.Bold), x, y, w, 17, parent);

    protected CheckBox Check(string text, int x, int y, int w, Control? parent = null, bool on = false, bool bold = true) =>
        Put(Retro.Use(new CheckBox { Text = text, FlatStyle = FlatStyle.System, Checked = on, BackColor = Retro.Face }, bold ? Retro.Bold : Retro.Plain), x, y, w, 17, parent);

    protected RetroLabel Label(string text, int x, int y, int w, int h = 14, Control? parent = null, IntPtr font = 0, uint format = Retro.Left) =>
        Put(new RetroLabel(text, font == 0 ? Retro.Bold : font, format), x, y, w, h, parent);

    protected SunkenBox Sunken(int x, int y, int w, int h, Control? parent = null, string text = "") => Put(new SunkenBox(text), x, y, w, h, parent);

    protected ComboBox Combo(int x, int y, int w, IEnumerable<string> items, int selected, Control? parent = null, bool bold = true)
    {
        var c = Retro.Use(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.System, MaxDropDownItems = 12 }, bold ? Retro.Bold : Retro.Plain);
        c.Items.AddRange([.. items]);
        if (c.Items.Count > 0) c.SelectedIndex = Math.Clamp(selected, 0, c.Items.Count - 1);
        return Put(c, x, y, w, 21, parent);
    }

    protected ListBox ListOf(int x, int y, int w, int h, IEnumerable<string> items, Control? parent = null)
    {
        var l = Retro.Use(new ListBox { IntegralHeight = false, BorderStyle = BorderStyle.Fixed3D }, Retro.Bold);
        l.Items.AddRange([.. items]);
        return Put(l, x, y, w, h, parent);
    }

    protected TextBox Entry(string text, int x, int y, int w, Control? parent = null, int h = 21) =>
        Put(Retro.Use(new TextBox { Text = text, BorderStyle = BorderStyle.Fixed3D, AutoSize = false }, Retro.Bold), x, y, w, h, parent);

    protected Spinner Spin(int x, int y, int w, int value, int min, int max, Control? parent = null) =>
        Put(new Spinner(value, min, max), x, y, w, 23, parent);

    protected PictureBox Picture(string art, int x, int y, Control? parent = null, bool sunken = false)
    {
        var image = Art.Get(art);
        int edge = sunken ? 1 : 0;
        var p = new PictureBox { BackColor = Retro.Face };
        p.Paint += (_, e) =>
        {
            Art.Draw(e.Graphics, image, edge, edge);
            if (sunken) Retro.Sunken(e.Graphics, p.ClientRectangle);
        };
        return Put(p, x, y, image.Width + 2 * edge, image.Height + 2 * edge, parent);
    }

    /// <summary>An etched horizontal line.</summary>
    protected void Line(int x, int y, int w, Control? parent = null)
    {
        var line = new Control { Enabled = false };
        line.Paint += (_, e) => { e.Graphics.DrawLine(Pens.Gray, 0, 0, w, 0); e.Graphics.DrawLine(Pens.White, 0, 1, w, 1); };
        Put(line, x, y, w, 2, parent);
    }

    /// <summary>The usual OK, Cancel and Help row. <paramref name="save"/> returns false to keep the window open.</summary>
    protected void OkCancelHelp(int okX, int y, Func<bool> save)
    {
        AcceptButton = Btn("&OK", okX, y, () => { if (save()) { DialogResult = DialogResult.OK; Close(); } });
        CancelButton = Btn("&Cancel", okX + 82, y, () => { DialogResult = DialogResult.Cancel; Close(); });
        Btn("&Help", okX + 164, y, () => HelpForm.Open(this, HelpTopic));
    }
}

/// <summary>A number box with up and down arrows.</summary>
class Spinner : Control
{
    readonly TextBox box;
    readonly int min, max;
    int value, held;
    readonly System.Windows.Forms.Timer repeat = new() { Interval = 350 };
    public event Action? Changed;

    public Spinner(int value, int min, int max)
    {
        (this.min, this.max, this.value) = (min, max, Math.Clamp(value, min, max));
        BackColor = Color.White;
        DoubleBuffered = true;
        box = Retro.Use(new TextBox { BorderStyle = BorderStyle.None, Text = this.value.ToString() }, Retro.Bold);
        Controls.Add(box);
        box.TextChanged += (_, _) =>
        {
            if (int.TryParse(box.Text, out int v) && v >= min && v <= max && v != this.value) { this.value = v; Changed?.Invoke(); }
        };
        box.Leave += (_, _) => box.Text = this.value.ToString();
        box.KeyDown += (_, e) => { if (e.KeyCode is Keys.Up or Keys.Down) { Value += e.KeyCode == Keys.Up ? 1 : -1; e.Handled = true; } };
        repeat.Tick += (_, _) => { repeat.Interval = 60; Value += held; };
        Disposed += (_, _) => repeat.Dispose();
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => value;
        set
        {
            int v = Math.Clamp(value, min, max);
            if (v == this.value) return;
            this.value = v;
            box.Text = v.ToString();
            Changed?.Invoke();
        }
    }

    Rectangle Arrows => new(Width - 17, 2, 15, Height - 4);

    protected override void OnLayout(LayoutEventArgs e) { box?.SetBounds(4, 5, Width - 23, Height - 8); base.OnLayout(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        box.Focus();
        if (!Arrows.Contains(e.Location)) return;
        held = e.Y < Height / 2 ? 1 : -1;
        Value += held;
        repeat.Interval = 350;
        repeat.Start();
    }

    protected override void OnMouseUp(MouseEventArgs e) => repeat.Stop();

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Retro.Sunken(g, ClientRectangle);
        var b = Arrows;
        using var face = new SolidBrush(Retro.Face);
        g.FillRectangle(face, b);
        g.DrawRectangle(Pens.Black, b.X, b.Y, b.Width - 1, b.Height - 1);
        int mid = b.Y + b.Height / 2, cx = b.X + 7;
        g.DrawLine(Pens.Black, b.X + 2, mid, b.Right - 3, mid);
        for (int i = 0; i < 4; i++)
        {
            g.FillRectangle(Brushes.Black, cx - i, mid - 6 + i, 2 * i + 1, 1);
            g.FillRectangle(Brushes.Black, cx - i, mid + 6 - i, 2 * i + 1, 1);
        }
    }
}
