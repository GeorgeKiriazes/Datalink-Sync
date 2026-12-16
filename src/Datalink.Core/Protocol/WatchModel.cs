namespace Datalink.Core.Protocol;

/// <summary>The devices the app can talk to. The number is the Datalink protocol version.</summary>
public enum WatchModel
{
    Datalink50_70 = 1,
    Datalink150 = 3,
    Datalink150s = 4,
    BeepwearPro = 6,
    EBrain = 7,
    Ironman = 9,
}

/// <summary>What each device can store, so the app only offers and sends what will work.</summary>
public sealed record WatchCapabilities(
    string Name, int Alarms, int AlarmTextLength, bool Appointments, bool Anniversaries, bool Lists,
    bool WristApps, bool Tunes, bool SoundOptions, int MemoryBytes)
{
    // Memory: the 70 has 1 KB and the 150 has 2 KB; a little is used by the watch itself.
    public static WatchCapabilities For(WatchModel model) => model switch
    {
        WatchModel.Datalink50_70 => new("Timex Data Link Watch (50 / 70)", 5, 8, true, true, true, false, false, false, 1024 - 14),
        WatchModel.Datalink150 => new("Timex Data Link 150 Watch", 5, 8, true, true, true, true, true, true, 2048 - 0x36),
        WatchModel.Datalink150s => new("Timex Data Link 150s Watch", 5, 8, true, true, true, true, true, true, 2048 - 0x36),
        WatchModel.BeepwearPro => new("Motorola Beepwear Pro", 8, 16, false, false, false, false, false, true, 4096),
        WatchModel.Ironman => new("Timex Ironman Triathlon", 10, 16, false, false, false, false, false, true, 1024 - 14),
        WatchModel.EBrain => new("DSI e-BRAIN", 0, 0, false, false, false, false, false, false, 4096),
        _ => throw new ArgumentOutOfRangeException(nameof(model)),
    };
}
