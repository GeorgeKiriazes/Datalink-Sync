// Opens every window with sample data and saves a picture of it, for the documentation and for comparing with the
// original.   dotnet run --project tools/screenshots -- <output folder>
using System.Runtime.InteropServices;
using Datalink.App;
using Datalink.Core.Protocol;
using Datalink.Core.Tunes;

static class Screenshots
{
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
    static string folder = "";

    [STAThread]
    static void Main(string[] args)
    {
        folder = Directory.CreateDirectory(args.Length > 0 ? args[0] : "screenshots").FullName;
        Application.SetHighDpiMode(HighDpiMode.DpiUnaware);
        Application.SetCompatibleTextRenderingDefault(false);
        // Never read or write the user's own data.
        Environment.SetEnvironmentVariable("DATALINK_DATA", Directory.CreateTempSubdirectory("datalink").FullName);

        var store = Store.Load();
        store.Device = WatchModel.Datalink150;
        var today = DateOnly.FromDateTime(DateTime.Today);
        store.Appointments.Add(new() { Date = today.AddDays(2), Time = new(10, 0), Message = "Sample Appt" });
        store.Anniversaries.Add(new() { Date = new(1977, today.AddDays(20).Month, 1), Text = "Sample Birthday" });
        store.Phones.Add(new() { Name = "Burdell George", Number = "4045555555", Type = "H" });
        store.Lists.Add(new() { Text = "Sample Task", Priority = 1 });
        store.Alarms[0] = new() { Audible = true, Time = new(9, 0), Message = "Sample" };
        store.WristApp = "Stopwatch"; store.SendWristApp = true; store.Theme = "Groovin"; store.TuneSlots = [SoundSlot.AlarmBeep];

        Shot("main", new MainForm(store));
        Shot("appointments", new AppointmentsForm(store));
        Shot("anniversaries", new AnniversariesForm(store));
        Shot("phone-numbers", new PhonesForm(store));
        Shot("make-a-list", new ListsForm(store));
        Shot("time-settings", new TimeSettingsForm(store));
        Shot("alarms", new AlarmsForm(store));
        Shot("wristapps", new WristAppsForm(store));
        Shot("watch-sounds", new SoundsForm(store));
        Shot("play-tunes", new TunesForm(store));
        Shot("import-ringtone", new RingtoneForm());
        Shot("import", new ImportForm(store));
        Shot("print", new PrintForm(store));
        Shot("about", new AboutForm(store));
        Shot("system-info", new SystemInfoForm(store));
        Shot("contact", new ContactForm());
        store.Output = OutputType.Adapter;
        Pages("tutorial", new TutorialForm(store, true), "&Next >", 8);
        store.Output = OutputType.Monitor;
        Pages("tutorial-crt", new TutorialForm(store, true), "&Next >", 6);
        store.Device = null;
        Pages("wizard", new WizardForm(store), "&Next >", 3);
        store.Device = WatchModel.Datalink150;
        Pages("setup", new WizardForm(store), "&Next >", 4);  // with a CRT monitor

        // Modal windows: photographed by a timer while the real sending sequence runs (simulated).
        store.Output = OutputType.Simulated;
        using var main = new MainForm(store);
        main.Show();
        Application.DoEvents();
        int n = 0;
        var timer = new System.Windows.Forms.Timer { Interval = 500, Enabled = true };
        timer.Tick += (_, _) =>
        {
            var top = Application.OpenForms.Cast<Form>().Last();
            if (top == main) return;
            n++;
            if (n == 1) { Save("send", top); store.ShowTutorial = false; Uncheck(top); Press(top, "Send"); }
            else if (n == 3) Save("sending", top);
            else if (n == 9) { Save("sent", top); timer.Interval = 900; Press(top, "&Details..."); }
            else if (n == 10) { Save("packets", top); Press(top, "&OK"); }
            else if (n >= 12) { timer.Stop(); Press(top, "&OK"); }
        };
        SendForm.Run(main, store, store.ToWatchData);
    }

    static IEnumerable<Control> All(Control c) => c.Controls.Cast<Control>().SelectMany(x => All(x).Prepend(x));
    static void Press(Form f, string text) => f.BeginInvoke(() => All(f).OfType<Button>().FirstOrDefault(b => b.Text == text)?.PerformClick());
    static void Uncheck(Form f) { foreach (var c in All(f).OfType<CheckBox>()) c.Checked = false; }

    static void Shot(string name, Form form) { using (form) { form.Show(); Settle(); Save(name, form); form.Hide(); } }

    static void Pages(string name, Form form, string button, int pages)
    {
        using (form)
        {
            form.Show();
            for (int i = 1; i <= pages; i++)
            {
                Settle();
                Save($"{name}-{i}", form);
                if (i < pages) All(form).OfType<Button>().First(b => b.Text == button).PerformClick();
            }
            form.Hide();
        }
    }

    static void Settle() { for (int i = 0; i < 20; i++) { Application.DoEvents(); Thread.Sleep(15); } }

    static void Save(string name, Form form)
    {
        // Only the window's own content: the title bar differs between Windows versions.
        using var bitmap = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
        using (var g = Graphics.FromImage(bitmap)) { IntPtr dc = g.GetHdc(); PrintWindow(form.Handle, dc, 3 /* client area, full content */); g.ReleaseHdc(dc); }
        bitmap.Save(Path.Combine(folder, name + ".png"));
        Console.WriteLine($"{name} {bitmap.Width}x{bitmap.Height}");
    }
}
