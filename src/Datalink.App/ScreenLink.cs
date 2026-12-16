using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Datalink.Core.Protocol;
using Datalink.Core.Transport;

namespace Datalink.App;

/// <summary>
/// Sends with the flashing lines of a CRT monitor (see ScreenFrames), on the monitor the given window is on. Every frame must
/// be on the screen for exactly one refresh, so it is drawn with OpenGL, which can wait for the monitor, on a thread of its own.
/// The screens and their texts are those of the original's CRT program.
/// </summary>
/// <param name="adjust">The user's correction of the line spacing, in percent.</param>
/// <param name="bounds">Part of the screen to use instead of all of it, for tests.</param>
/// <param name="light">Brightness of the lines, for tests.</param>
sealed class ScreenLink(IntPtr owner, int adjust = 0, Rectangle? bounds = null, float light = 1) : IWatchLink
{
    const double CalibrationSeconds = 2;
    const int TextWidth = 1280, TextHeight = 64;  // at the top of a 640 x 480 screen, twice as fine
    readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously), done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Thread? thread;
    CancellationToken cancel;
    volatile bool closing, testing;
    volatile List<ScreenFrame>? frames;
    bool accepted;
    IntPtr window, dc, context;
    uint texture;
    Rectangle area;

    /// <summary>Measured before sending, as the original did.</summary>
    public ScreenTiming Screen { get; private set; } = new(60, Adjust: adjust);
    /// <summary>Refreshes that came too late while sending. The watch then misses bytes, and reports an error.</summary>
    public int Missed { get; private set; }

    public string? Problem => Missed == 0 ? null
        : $"The screen was late {Missed} time{(Missed == 1 ? "" : "s")}. If the watch shows an error,\nclose other programs and click Retry.";

    public Task PrepareAsync(CancellationToken cancel)
    {
        this.cancel = cancel;
        thread = new(Run) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "CRT" };
        thread.Start();
        return ready.Task;
    }

    public TimeSpan ClockDelay(IReadOnlyList<Packet> packets) => ScreenFrames.ClockDelay(packets, Screen);

    public Task SendAsync(IReadOnlyList<Packet> packets, IProgress<SendProgress>? progress, CancellationToken cancel)
    {
        frames = ScreenFrames.From(packets, Screen);
        return done.Task;
    }

    /// <summary>
    /// Shows the synchronizing signal until Enter or Esc is pressed. The arrow keys change the line spacing, which is in
    /// Screen.Adjust afterwards. Esc throws OperationCanceledException.
    /// </summary>
    public Task TestAsync()
    {
        testing = true;
        return done.Task;
    }

    public void Dispose()
    {
        closing = true;
        thread?.Join();
    }

    // ---- the thread ----

    void Run()
    {
        try
        {
            SetThreadDpiAwarenessContext(-4);  // real pixels: Windows may not stretch this window like the others
            Open();
            Calibrate();
            ready.SetResult();
            while (frames == null && !testing) Show(null);
            if (testing) Test(); else Send(frames!);
            done.SetResult();
        }
        catch (Exception e) { if (!ready.TrySetException(e)) done.TrySetException(e); }
        finally { Close(); }
    }

    void Calibrate()
    {
        WriteText("Timex Data Link Auto Calibration", "Please wait while the monitor is calibrated");
        var intervals = new List<double>();
        var start = Stopwatch.StartNew();
        for (double last = 0; start.Elapsed.TotalSeconds < CalibrationSeconds;)
        {
            Show(null, text: true);
            double now = start.Elapsed.TotalMilliseconds;
            if (last > 300) intervals.Add(now - last);  // the first moments are uneven
            last = now;
        }
        if (intervals.Count > 0)
        {
            // Some refreshes may have been missed, so they are counted with the help of the usual interval.
            double usual = intervals.Order().ElementAt(intervals.Count / 2);
            Screen = Screen with { RefreshRate = 1000 * intervals.Sum(t => Math.Round(t / usual)) / intervals.Sum() };
        }
        if (!Screen.Fits)
            throw new DatalinkException($"This screen refreshes {Screen.RefreshRate:0} times a second. Choose {ScreenTiming.Slowest} to {ScreenTiming.Fastest} in Windows' display settings.");
    }

    void Send(List<ScreenFrame> frames)
    {
        // Everything is worked out beforehand, to keep the timing even. The text changes only in the pauses between packets,
        // where a late refresh does no harm.
        var lines = frames.Select(Lines).ToArray();
        bool text = HasRoomForText;
        int percent = -1;
        var intervals = new List<double>(frames.Count);  // how long each picture with lines was on the screen
        long last = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            if (text && i * 100 / lines.Length is var now && now != percent && (i == 0 || lines[i - 1].Length == 0 && lines[i].Length == 0))
                WriteText("Timex Data Link Transmission", "Press <ENTER> to abort", $"{percent = now}% Sent");
            Show(lines[i], text);
            if (accepted) throw new OperationCanceledException();
            long shown = Stopwatch.GetTimestamp();
            if (i > 0 && lines[i - 1].Length > 0) intervals.Add(Stopwatch.GetElapsedTime(last, shown).TotalMilliseconds);
            last = shown;
        }
        Show(null);  // the last picture must also end in time
        Missed = ScreenFrames.Missed(intervals, Screen.RefreshRate);
    }

    void Test()
    {
        while (!accepted)
        {
            int adjust = Screen.Adjust;
            WriteText("Timex Data Link Synchronization", "Press <ENTER> when the watch beeps, <ESC> to cancel, <UP/DOWN> to adjust", $"{Screen.RefreshRate:0} Hz {adjust:+0;-0;+0}%");
            int[][] flash = [.. ScreenFrames.SyncFlash(Screen).Select(Lines)];
            while (!accepted && adjust == Screen.Adjust)
                foreach (var lines in flash) Show(lines, HasRoomForText || adjust != 0);
        }
    }

    int[] Lines(ScreenFrame frame) => ScreenFrames.Lines(frame, area.Height, Screen);

    /// <summary>At high refresh rates the lines begin at the top of the screen.</summary>
    bool HasRoomForText => Lines(new(0, 0))[0] > area.Height * 0.07;

    void Open()
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        GetMonitorInfo(MonitorFromWindow(owner, 2), ref info);
        area = bounds ?? Rectangle.FromLTRB(info.Left, info.Top, info.Right, info.Bottom);
        if (Blanking(info.Left, info.Top) is { } blanking) Screen = Screen with { Blanking = blanking };

        var kind = new WindowClass { Style = 0x20 /* keeps its device context */, Procedure = GetProcAddress(GetModuleHandle("user32.dll"), "DefWindowProcW"), Name = "DatalinkCrt" };
        RegisterClass(ref kind);  // fails if it exists already, which is fine
        window = CreateWindowEx(8 /* topmost */, kind.Name, "Timex Data Link", 0x90000000 /* visible, no border */, area.X, area.Y, area.Width, area.Height, 0, 0, 0, 0);
        dc = GetDC(window);
        var format = new PixelFormat { Size = 40, Version = 1, Flags = 0x25 /* window, OpenGL, two buffers */, ColorBits = 32 };
        if (window == 0 || !SetPixelFormat(dc, ChoosePixelFormat(dc, ref format), ref format) || (context = wglCreateContext(dc)) == 0 || !wglMakeCurrent(dc, context)
            || wglGetProcAddress("wglSwapIntervalEXT") is var wait && wait == 0)
            throw new DatalinkException("This PC's graphics driver cannot draw in step with the monitor.");
        Marshal.GetDelegateForFunctionPointer<SwapInterval>(wait)(1);
        SetForegroundWindow(window);
        ShowCursor(false);
        glViewport(0, 0, area.Width, area.Height);
        glGenTextures(1, out texture);
    }

    void Close()
    {
        if (context != 0) { wglMakeCurrent(0, 0); wglDeleteContext(context); }
        if (window != 0) { ShowCursor(true); DestroyWindow(window); }
    }

    /// <summary>Draws a frame and waits until it is on the screen.</summary>
    void Show(int[]? lines, bool text = false)
    {
        while (PeekMessage(out var m, 0, 0, 0, 1))
        {
            if (m.Id == 0x100 && (m.L >> 30 & 1) == 0)  // a key, but not one that was already down
                switch (m.W)
                {
                    case 0x1B: throw new OperationCanceledException();
                    case 0x0D: accepted = true; break;
                    case 0x26 when testing: Screen = Screen with { Adjust = Math.Min(Screen.Adjust + 1, ScreenTiming.AdjustLimit) }; break;
                    case 0x28 when testing: Screen = Screen with { Adjust = Math.Max(Screen.Adjust - 1, -ScreenTiming.AdjustLimit) }; break;
                }
            DispatchMessage(ref m);
        }
        if (closing || cancel.IsCancellationRequested || !IsWindow(window)) throw new OperationCanceledException();

        glDisable(Scissor);
        glClearColor(0, 0, 0, 1);
        glClear(ColorBuffer);
        if (text) DrawText();
        glEnable(Scissor);
        glClearColor(light, light, light, 1);
        int height = ScreenFrames.LineHeight(area.Height);
        foreach (int y in lines ?? [])
        {
            glScissor(0, area.Height - y - height, area.Width, height);  // OpenGL counts from the bottom
            glClear(ColorBuffer);
        }
        SwapBuffers(dc);
        glFinish();  // returns once the monitor has taken the frame
    }

    /// <summary>Two lines in the middle and one on the right, as on the original's screens.</summary>
    void WriteText(string title, string keys, string right = "")
    {
        using var bitmap = new Bitmap(TextWidth, TextHeight, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(bitmap))
        using (var font = new Font("Consolas", 27, FontStyle.Bold, GraphicsUnit.Pixel))
        {
            void Write(string text, int y, TextFormatFlags where) => TextRenderer.DrawText(g, text, font, new Rectangle(0, y, TextWidth - 16, 32), Color.White, Color.Black, where | TextFormatFlags.NoPrefix);
            Write(title, 0, TextFormatFlags.HorizontalCenter);
            Write(keys, 32, TextFormatFlags.HorizontalCenter);
            if (right != "") Write(right, 0, TextFormatFlags.Right);
        }
        var data = bitmap.LockBits(new(0, 0, TextWidth, TextHeight), ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        glBindTexture(Texture2D, texture);
        glTexParameteri(Texture2D, 0x2800, 0x2601);  // smooth when smaller
        glTexParameteri(Texture2D, 0x2801, 0x2601);  // and when larger
        glTexImage2D(Texture2D, 0, 0x1907, TextWidth, TextHeight, 0, 0x80E1, 0x1401, data.Scan0);
        bitmap.UnlockBits(data);
    }

    void DrawText()
    {
        // As wide as a screen of the usual shape, at the top
        double width = Math.Min(area.Width, area.Height * 4 / 3.0);
        float x = (float)(width / area.Width), bottom = (float)(1 - 2 * width * TextHeight / TextWidth / area.Height);
        glEnable(Texture2D);
        glColor3f(light, light, light);
        glBegin(7);
        glTexCoord2f(0, 1); glVertex2f(-x, bottom);
        glTexCoord2f(1, 1); glVertex2f(x, bottom);
        glTexCoord2f(1, 0); glVertex2f(x, 1);
        glTexCoord2f(0, 0); glVertex2f(-x, 1);
        glEnd();
        glDisable(Texture2D);
    }

    /// <summary>All lines of the monitor's signal divided by the visible ones, from the settings of the graphics card.</summary>
    static double? Blanking(int left, int top)
    {
        // Two lists of records, 18 and 16 numbers long: which picture goes to which monitor, and the details of both.
        if (GetDisplayConfigBufferSizes(2, out int pathCount, out int modeCount) != 0) return null;
        int[] paths = new int[pathCount * 18], modes = new int[modeCount * 16];
        if (QueryDisplayConfig(2, ref pathCount, paths, ref modeCount, modes, 0) != 0) return null;
        for (int p = 0; p < pathCount; p++)
        {
            int picture = paths[p * 18 + 3], signal = paths[p * 18 + 8];
            if (picture < 0 || picture >= modeCount || signal < 0 || signal >= modeCount || modes[picture * 16 + 7] != left || modes[picture * 16 + 8] != top) continue;
            double visible = modes[signal * 16 + 11], all = modes[signal * 16 + 13];
            return all / visible is > 1 and < 1.15 ? all / visible : null;
        }
        return null;
    }

    // ---- Windows and OpenGL ----

    const uint Scissor = 0x0C11, ColorBuffer = 0x4000, Texture2D = 0x0DE1;
    delegate bool SwapInterval(int refreshes);

    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Size, Left, Top, Right, Bottom, WorkLeft, WorkTop, WorkRight, WorkBottom, Flags; }
    [StructLayout(LayoutKind.Sequential)] struct Message { public IntPtr Window; public uint Id; public IntPtr W, L; public uint Time; public int X, Y, Private; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WindowClass { public uint Style; public IntPtr Procedure; public int Extra, WindowExtra; public IntPtr Instance, Icon, Cursor, Background; public string? Menu; public string Name; }
    [StructLayout(LayoutKind.Sequential, Size = 40)] struct PixelFormat { public ushort Size, Version; public uint Flags; public byte Type, ColorBits; }

    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out int paths, out int modes);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref int pathCount, [Out] int[] paths, ref int modeCount, [Out] int[] modes, IntPtr topology);
    [DllImport("user32.dll", EntryPoint = "RegisterClassW", CharSet = CharSet.Unicode)] static extern ushort RegisterClass(ref WindowClass kind);
    [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode)]
    static extern IntPtr CreateWindowEx(uint extra, string kind, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr data);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern int ShowCursor(bool show);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll", EntryPoint = "PeekMessageW")] static extern bool PeekMessage(out Message message, IntPtr window, uint first, uint last, uint remove);
    [DllImport("user32.dll", EntryPoint = "DispatchMessageW")] static extern IntPtr DispatchMessage(ref Message message);
    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr module, string name);
    [DllImport("gdi32.dll")] static extern int ChoosePixelFormat(IntPtr dc, ref PixelFormat format);
    [DllImport("gdi32.dll")] static extern bool SetPixelFormat(IntPtr dc, int index, ref PixelFormat format);
    [DllImport("gdi32.dll")] static extern bool SwapBuffers(IntPtr dc);
    [DllImport("opengl32.dll")] static extern IntPtr wglCreateContext(IntPtr dc);
    [DllImport("opengl32.dll")] static extern bool wglMakeCurrent(IntPtr dc, IntPtr context);
    [DllImport("opengl32.dll")] static extern bool wglDeleteContext(IntPtr context);
    [DllImport("opengl32.dll", CharSet = CharSet.Ansi)] static extern IntPtr wglGetProcAddress(string name);
    [DllImport("opengl32.dll")] static extern void glViewport(int x, int y, int w, int h);
    [DllImport("opengl32.dll")] static extern void glEnable(uint what);
    [DllImport("opengl32.dll")] static extern void glDisable(uint what);
    [DllImport("opengl32.dll")] static extern void glClearColor(float r, float g, float b, float a);
    [DllImport("opengl32.dll")] static extern void glClear(uint what);
    [DllImport("opengl32.dll")] static extern void glScissor(int x, int y, int w, int h);
    [DllImport("opengl32.dll")] static extern void glFinish();
    [DllImport("opengl32.dll")] static extern void glGenTextures(int count, out uint texture);
    [DllImport("opengl32.dll")] static extern void glBindTexture(uint kind, uint texture);
    [DllImport("opengl32.dll")] static extern void glTexParameteri(uint kind, uint name, int value);
    [DllImport("opengl32.dll")] static extern void glTexImage2D(uint kind, int level, int inside, int w, int h, int border, uint format, uint type, IntPtr data);
    [DllImport("opengl32.dll")] static extern void glColor3f(float r, float g, float b);
    [DllImport("opengl32.dll")] static extern void glBegin(uint shape);
    [DllImport("opengl32.dll")] static extern void glEnd();
    [DllImport("opengl32.dll")] static extern void glTexCoord2f(float x, float y);
    [DllImport("opengl32.dll")] static extern void glVertex2f(float x, float y);
}
