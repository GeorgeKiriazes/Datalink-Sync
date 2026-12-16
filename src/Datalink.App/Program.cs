using System.Diagnostics;

namespace Datalink.App;

static class Program
{
    public static readonly Icon AppIcon = LoadIcon();
    public static string Version => typeof(Program).Assembly.GetName().Version!.ToString(3);

    static Icon LoadIcon()
    {
        using var stream = typeof(Program).Assembly.GetManifestResourceStream("app.ico")!;
        return new Icon(stream);
    }

    [STAThread]
    static void Main()
    {
        // No visual styles, so Windows draws its classic controls. Windows scales the whole window on high-resolution
        // screens, which keeps every pixel position as in the original.
        Application.SetHighDpiMode(HighDpiMode.DpiUnaware);
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (_, e) => Retro.Error(null, "Something went wrong:\n\n" + e.Exception.Message);

        var store = Store.Load();
        using (var splash = new SplashForm())
        {
            var shown = Stopwatch.StartNew();
            splash.Show();
            while (shown.ElapsedMilliseconds < 1200) { Application.DoEvents(); Thread.Sleep(15); }
        }
        Application.Run(new MainForm(store));
    }
}

sealed class SplashForm : Form
{
    public SplashForm()
    {
        var art = Art.Get("splash");
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = art.Size;
        ShowInTaskbar = false;
        Paint += (_, e) => Art.Draw(e.Graphics, art, 0, 0);
    }
}
