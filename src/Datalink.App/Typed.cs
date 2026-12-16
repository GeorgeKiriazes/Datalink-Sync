using System.Globalization;

namespace Datalink.App;

/// <summary>Turns typed dates and times into the original's way of writing them.</summary>
static class Typed
{
    static readonly CultureInfo Us = CultureInfo.GetCultureInfo("en-US");

    public static string Date(string s) => s == "" ? "" : ToDate(s).ToString("M/d/yyyy", Us);
    public static DateOnly ToDate(string s) =>
        DateTime.TryParse(s, Us, out var d) && d.Year is >= 1900 and <= 2099 ? DateOnly.FromDateTime(d) : throw new FormatException("Invalid date!");

    public static string Time(string s, int step = 1)
    {
        if (s == "") return "";
        var t = ToTime(s);
        return Time(t.AddMinutes(-(t.Minute % step)));
    }
    public static string Time(TimeOnly t) => t.ToString("h:mm tt", Us);
    public static TimeOnly ToTime(string s) => DateTime.TryParse(s.All(char.IsAsciiDigit) && s.Length <= 2 ? s + ":00" : s, Us, DateTimeStyles.NoCurrentDateDefault, out var d)
        ? TimeOnly.FromDateTime(d) : throw new FormatException("Invalid time!");
}
