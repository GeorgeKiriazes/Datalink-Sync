namespace Datalink.Core.Protocol;

/// <summary>Everything that can be sent to a watch in one go. Null or empty parts are left alone on the watch.</summary>
public sealed class WatchData
{
    public List<ClockSetting> Clocks { get; } = [];
    public List<Alarm> Alarms { get; } = [];
    public Database? Database { get; set; }
    public SoundOptions? Sounds { get; set; }
    public byte[]? SoundTheme { get; set; }
    public byte[]? WristApp { get; set; }
}

public enum DateStyle { MDY_Dash = 0, DMY_Dash = 1, YMD_Dash = 2, MDY_Dot = 4, DMY_Dot = 5, YMD_Dot = 6 }

/// <param name="Zone">1 or 2; the watch shows zone 1 by default.</param>
/// <param name="Name">Three letters such as EST.</param>
/// <param name="UtcOffsetMinutes">Standard-time offset; only the Beepwear Pro uses it.</param>
public sealed record ClockSetting(int Zone, DateTime Time, string Name, bool Is24Hour,
    DateStyle DateStyle = DateStyle.MDY_Dash, int UtcOffsetMinutes = 0);

/// <param name="Month">With Day: yearly alarm. Day alone: monthly. Neither: daily. Ignored by the 150 and 150s.</param>
public sealed record Alarm(int Number, bool Audible, TimeOnly Time, string Message, int? Month = null, int? Day = null);

public sealed record SoundOptions(bool HourlyChime, bool ButtonBeep);

/// <summary>The part of the watch's memory that is always replaced as a whole.</summary>
public sealed class Database
{
    public List<Appointment> Appointments { get; } = [];
    public List<ListItem> Lists { get; } = [];
    public List<PhoneNumber> PhoneNumbers { get; } = [];
    public List<Anniversary> Anniversaries { get; } = [];

    /// <summary>0 to 30 in steps of 5, or null for no reminder beep.</summary>
    public int? AppointmentNoticeMinutes { get; set; }
}

public sealed record Appointment(DateTime Time, string Message);
public sealed record ListItem(string Text, int? Priority = null);
public sealed record PhoneNumber(string Name, string Number, string Type = " ");
public sealed record Anniversary(DateOnly Date, string Text);
