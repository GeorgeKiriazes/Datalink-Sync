namespace Datalink.App;

/// <summary>Reads appointments, anniversaries, phone numbers or lists from a CSV file.</summary>
static class CsvImport
{
    /// <param name="kind">0 appointments, 1 anniversaries, 2 phone book, 3 list</param>
    public static (int Added, int Skipped) Run(Store store, string path, int kind, bool replace)
    {
        var appointments = new List<AppointmentRow>();
        var anniversaries = new List<AnniversaryRow>();
        var phones = new List<PhoneRow>();
        var lists = new List<ListRow>();
        int skipped = 0;
        using var reader = new StreamReader(path);
        for (int number = 0; ReadRecord(reader) is { } f; number++)
        {
            if (f.All(string.IsNullOrWhiteSpace)) continue;
            string F(int i) => i < f.Count ? f[i].Trim() : "";
            string Need(int i, int max = 31) => F(i) != "" ? F(i)[..Math.Min(max, F(i).Length)] : throw new FormatException();
            try
            {
                switch (kind)
                {
                    case 0: appointments.Add(new() { Date = Typed.ToDate(Need(0)), Time = Typed.ToTime(Typed.Time(Need(1), 15)), Message = Need(2) }); break;
                    case 1: anniversaries.Add(new() { Date = Typed.ToDate(Need(0)), Text = Need(1) }); break;
                    case 2:
                        string digits = string.Concat(Need(1, 99).ToUpperInvariant().Where(c => !"-() ./+".Contains(c)));
                        if (digits.Length is 0 or > 12 || digits.Any(c => !char.IsAsciiDigit(c) && !"CFHPW".Contains(c))) throw new FormatException();
                        string type = F(2).ToUpperInvariant();
                        phones.Add(new() { Name = Need(0), Number = digits, Type = type != "" && "HWFCP".Contains(type[0]) ? type[..1] : "" });
                        break;
                    default: lists.Add(new() { Text = Need(0), Priority = int.TryParse(F(1).Split(' ')[0], out int p) && p is >= 1 and <= 5 ? p : 0 }); break;
                }
            }
            catch (FormatException) { if (number > 0) skipped++; }  // the first line may hold column names
        }
        int added = appointments.Count + anniversaries.Count + phones.Count + lists.Count;
        if (added == 0) return (0, skipped);
        int Merge<T>(List<T> into, List<T> rows)
        {
            if (rows.Count == 0) return 0;
            if (replace) into.Clear();
            int room = Math.Max(0, 255 - into.Count);
            into.AddRange(rows.Take(room));
            return Math.Max(0, rows.Count - room);
        }
        int tooMany = Merge(store.Appointments, appointments) + Merge(store.Anniversaries, anniversaries) + Merge(store.Phones, phones) + Merge(store.Lists, lists);
        return (added - tooMany, skipped + tooMany);
    }

    /// <summary>Reads one record; quoted fields may contain commas and line breaks.</summary>
    static List<string>? ReadRecord(TextReader reader)
    {
        if (reader.Peek() < 0) return null;
        var fields = new List<string>();
        var field = new System.Text.StringBuilder();
        bool quoted = false;
        while (true)
        {
            int c = reader.Read();
            if (c < 0) break;
            if (quoted)
            {
                if (c != '"') field.Append((char)c);
                else if (reader.Peek() == '"') { reader.Read(); field.Append('"'); }
                else quoted = false;
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { fields.Add(field.ToString()); field.Clear(); }
            else if (c == '\n') break;
            else if (c != '\r') field.Append((char)c);
        }
        fields.Add(field.ToString());
        return fields;
    }
}
