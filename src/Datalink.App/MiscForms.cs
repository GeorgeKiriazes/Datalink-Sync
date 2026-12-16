using System.Drawing.Printing;
using System.Globalization;
using Datalink.Core.Protocol;

namespace Datalink.App;

sealed class AboutForm : RetroForm
{
    public AboutForm(Store store) : base("About Timex Data Link", 462, 217)
    {
        Picture("app", 16, 16);
        Label($"Timex Data Link for Windows 11, Version {Program.Version}", 56, 20, 390);
        Label("A recreation of Timex Data Link 2.1d", 56, 35, 390);
        Line(16, 55, 428);
        Label("Original software jointly developed by\nTimex Corporation and Microsoft Corporation", 16, 66, 428, 30, format: Retro.Center);
        Line(16, 106, 428);
        Label("Not made or endorsed by Timex or Microsoft. The watch protocol comes from timex_datalink_client (MIT license). " +
            "The Pico firmware is a separate project, DIY_Datalink_Adapter by famiclone6502. See the notices in the program's folder.", 16, 119, 310, 84, font: Retro.Plain, format: Retro.Wrap);
        var ok = Btn("&OK", 346, 141, Close, 98);
        Btn("&System Info...", 346, 173, () => new SystemInfoForm(store).ShowDialog(this), 98);
        AcceptButton = CancelButton = ok;
    }
}

sealed class SystemInfoForm : RetroForm
{
    public SystemInfoForm(Store store) : base("Timex Data Link System Information", 441, 230)
    {
        string[] ports = Core.Transport.AdapterLink.PortNames(), pico = Core.Transport.AdapterLink.PicoPorts();
        (string, string)[] rows =
        [
            ("Timex Data Link version:", Program.Version), ("Device type:", store.Can.Name),
            ("Output type:", store.UseAdapter ? "Timex Notebook Adapter" : "Simulated Sync"),
            ("Adapter port:", store.Port == "" ? "Automatic" : store.Port),
            ("Serial ports found:", ports.Length == 0 ? "None" : string.Join(", ", ports)),
            ("Raspberry Pi Pico found on:", pico.Length == 0 ? "None" : string.Join(", ", pico)),
            ("Microsoft Windows version:", Environment.OSVersion.Version.ToString()), (".NET version:", Environment.Version.ToString()),
            ("Sound themes:", Catalog.Themes.Count.ToString()), ("WristApps:", Catalog.WristApps.Count.ToString()),
        ];
        for (int i = 0; i < rows.Length; i++)
        {
            Label(rows[i].Item1, 11, 12 + 17 * i, 180, font: Retro.Plain);
            Label(rows[i].Item2, 210, 12 + 17 * i, 220, font: Retro.Plain);
        }
        var ok = Btn("OK", 355, 196, Close, 75, 23, bold: false);
        AcceptButton = CancelButton = ok;
    }
}

sealed class ContactForm : RetroForm
{
    public ContactForm() : base("Contact Information", 575, 417)
    {
        Frame("", 18, 16, 535, 381);
        Picture("logo-timex-flat", 34, 12);
        Picture("logo-datalink-flat", 34, 40);
        Picture("contact-icon", 488, 34);
        Label("For answers to technical questions\nplease check the Timex Data Link\nHelp Information first.", 34, 92, 230, 42);
        Label("The support addresses below are the original ones from 1997. They are shown for history only.", 34, 142, 230, 42, font: Retro.Plain, format: Retro.Wrap);
        Picture("contact", 34, 230, sunken: true);
        Label("To locate your nearest Timex Data Link\nwatch retailer or for other Timex Sales\nand Customer Service questions,\ncontact:", 302, 92, 240, 56);
        Label("Timex Data Link\nPO Box 2740\nLittle Rock, AR 72203-9725", 302, 164, 230, 42);
        (string, string)[] phones = [("USA", "1 800 367 8463 or 1 501 372 1111"), ("Canada", "1 800 263 0981"), ("Europe", "44 171 630 8180"), ("France", "33 1 47 29 11 60"), ("Germany", "49 89 3605210")];
        for (int i = 0; i < phones.Length; i++)
        {
            Label(phones[i].Item1, 302, 228 + 16 * i, 56, font: Retro.Plain);
            Label(phones[i].Item2, 362, 228 + 16 * i, 180, font: Retro.Plain).ForeColor = Retro.Navy;
        }
        var ok = Btn("&OK", 440, 361, Close, 93, 23);
        AcceptButton = CancelButton = ok;
    }
}

/// <summary>Help pages. Windows can no longer open the original's .HLP files, so these are new texts.</summary>
sealed class HelpForm : RetroForm
{
    public static readonly string[] Topics = ["Overview", "Setup", "Sending Data", "Appointments", "Anniversaries", "Phone Numbers", "Make a List", "Time Settings", "Alarms", "WristApps", "Watch Sounds", "Play Tunes", "Import", "Your Watch"];

    HelpForm(string topic) : base("Timex Data Link Help", 600, 400)
    {
        var list = ListOf(12, 12, 140, 346, Topics);
        var title = Label("", 166, 12, 420, 22, font: Retro.Heading);
        var text = Put(Retro.Use(new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.White }, Retro.Plain), 164, 38, 424, 320);
        list.SelectedIndexChanged += (_, _) =>
        {
            title.Text = (string)list.SelectedItem!;
            text.Text = (Art.Text("help/" + title.Text) ?? "").ReplaceLineEndings("\r\n").Trim();
            text.Select(0, 0);
        };
        list.SelectedIndex = Math.Max(0, Array.IndexOf(Topics, topic));
        var ok = Btn("&Close", 268, 366, Close);
        CancelButton = ok;
    }

    public static void Open(Form owner, string topic) { using var form = new HelpForm(topic); form.ShowDialog(owner); }
}

/// <summary>Imports a comma-separated (CSV) file. The columns are described on the Import help page.</summary>
sealed class ImportForm : RetroForm
{
    protected override string HelpTopic => "Import";

    public ImportForm(Store store) : base("Import File", 508, 300)
    {
        Label("File &Name:", 17, 14, 120);
        var file = Entry("", 17, 32, 386);
        Btn("&Browse...", 420, 30, () =>
        {
            using var open = new OpenFileDialog { Filter = "CSV Files (*.csv)|*.csv|All Files (*.*)|*.*", Title = "Import File" };
            if (open.ShowDialog(this) == DialogResult.OK) file.Text = open.FileName;
        }, 72);
        var kind = Frame("Database", 16, 70, 165, 121);
        RadioButton[] kinds = [Option("&Appointments", 32, 94, 130, kind, true), Option("Anniver&saries", 32, 118, 130, kind), Option("&Phone Book", 32, 142, 130, kind), Option("&List", 32, 166, 130, kind)];
        var how = Frame("Import Type", 200, 70, 205, 121);
        Option("Merge with &Existing Data", 216, 94, 180, how, true);
        var replace = Option("&Replace Existing Data", 216, 118, 180, how);
        Label("Each line is one entry. Appointments: date, time, text.\nAnniversaries: date, text.  Phone book: name, number, type.\nList: text, priority.", 17, 204, 400, 44, font: Retro.Plain);
        AcceptButton = Btn("&Import", 140, 260, () =>
        {
            if (file.Text.Trim() == "") { Retro.Error(this, "Import file has not been specified!"); return; }
            try
            {
                var (added, skipped) = CsvImport.Run(store, file.Text.Trim(), Array.FindIndex(kinds, k => k.Checked), replace.Checked);
                if (added == 0) { Retro.Error(this, "Import file format is invalid!"); return; }
                Retro.Info(this, $"{added} records imported." + (skipped > 0 ? $"\n\nSome (or all) records have not been imported!\n{skipped} lines were left out because a field was blank or invalid." : ""));
                DialogResult = DialogResult.OK;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Retro.Error(this, e is FileNotFoundException ? "File does not exist!" : "The file could not be read. File may be in use by another application."); }
        }, 72);
        CancelButton = Btn("&Cancel", 222, 260, Close, 72);
        Btn("&Help", 304, 260, () => HelpForm.Open(this, HelpTopic), 72);
    }
}

sealed class PrintForm : RetroForm
{
    public PrintForm(Store store) : base("Print Database", 220, 203)
    {
        var frame = Frame("Database type", 31, 16, 165, 129);
        var appointments = Check("&Appointments", 47, 40, 130, frame);
        var anniversaries = Check("A&nniversaries", 47, 64, 130, frame);
        var phones = Check("Phone &Book", 47, 88, 130, frame);
        var lists = Check("&List", 47, 112, 130, frame);
        AcceptButton = Btn("&Print", 40, 164, () =>
        {
            var lines = new List<string>();
            void Section(bool on, string title, IEnumerable<string> rows) { if (on) lines.AddRange([title, new('-', title.Length), .. rows, ""]); }
            var us = CultureInfo.InvariantCulture;
            Section(appointments.Checked, "Appointments", store.Appointments.Select(a => $"{a.Date.ToString("MM/dd/yyyy", us)}  {a.Time.ToString("hh:mm tt", us)}  {a.Message}"));
            Section(anniversaries.Checked, "Anniversaries", store.Anniversaries.Select(a => $"{a.Date.ToString("MM/dd/yyyy", us)}  {a.Text}"));
            Section(phones.Checked, "Phone Book", store.Phones.Select(p => $"{p.Name,-32}{p.Number,-14}{p.Type}"));
            Section(lists.Checked, "List", store.Lists.Select(l => $"{(l.Priority == 0 ? "-" : l.Priority)}  {l.Text}"));
            if (lines.Count == 0) { Retro.Error(this, "Database type has not been specified!"); return; }
            Print(lines);
        });
        CancelButton = Btn("&Cancel", 121, 164, Close);
    }

    void Print(List<string> lines)
    {
        using var document = new PrintDocument { DocumentName = "Timex Data Link" };
        using var font = new Font("Courier New", 10);
        int at = 0;
        document.PrintPage += (_, e) =>
        {
            float height = font.GetHeight(e.Graphics!), y = e.MarginBounds.Top;
            for (; at < lines.Count && y + height < e.MarginBounds.Bottom; at++, y += height) e.Graphics!.DrawString(lines[at], font, Brushes.Black, e.MarginBounds.Left, y);
            e.HasMorePages = at < lines.Count;
        };
        using var choose = new PrintDialog { Document = document, UseEXDialog = true };
        if (choose.ShowDialog(this) != DialogResult.OK) return;
        try { document.Print(); Close(); }
        catch (Exception e) when (e is InvalidPrinterException or System.ComponentModel.Win32Exception) { Retro.Error(this, "Printing failed: " + e.Message); }
    }
}
