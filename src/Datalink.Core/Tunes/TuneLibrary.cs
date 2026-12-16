namespace Datalink.Core.Tunes;

/// <summary>
/// The tunes Play Tunes starts with. The first group was written for this app with the watch's own notes, so it plays
/// exactly as intended. The second group is old public-domain melodies, fitted to the closest notes the watch has.
/// </summary>
public static class TuneLibrary
{
    public static IEnumerable<Tune> StarterTunes()
    {
        yield return Exact("Level Up", "C6 1, D6 1, F6 1, G#6 1, C7 1, D7 1, F7 1, G#7 4");
        yield return Exact("Night Shift", "F5 2, G#5 2, C6 2, D6 4, C6 2, G#5 4, F5 2, G#5 2, C6 2, F6 4, D6 2, C6 6, - 2, F5 2, G#5 2, D6 2, C6 4, G#5 2, F5 6");
        yield return Exact("Space Cadet", "C7 1, C6 1, C7 1, C6 1, D7 1, D6 1, D7 1, D6 1, F7 1, F6 1, F7 1, F6 1, G#7 2, - 1, G#7 2, - 1, C8 6");
        yield return Exact("Robot Walk", "F5 2, - 1, F5 1, C6 2, - 1, F5 1, G#5 2, - 1, F5 1, D6 1, C6 1, G#5 2, - 2");
        yield return Exact("Siren", "G#6 4, D6 4, G#6 4, D6 4, G#6 4, D6 4");

        yield return Tune.FromRtttl("Beethoven's Fifth:d=8,o=5,b=150:p,g,g,g,2d#,p,f,f,f,2d");
        yield return Tune.FromRtttl("Westminster Chimes:d=4,o=5,b=100:e,c,d,2g4,p,g4,d,e,2c");
        yield return Tune.FromRtttl("La Cucaracha:d=8,o=5,b=180:c,c,c,4f.,4a,c,c,c,4f.,4a,4p,4f,8f,8e,8e,8d,8d,2c");
        yield return Tune.FromRtttl("Reveille:d=8,o=5,b=180:c,f,a,f,c6,f,a,f,c6,f,a,f,c6,f,4a,f,c");
    }

    static Tune Exact(string name, string notes) => new(name, [.. notes.Split(',').Select(part =>
    {
        string[] f = part.Trim().Split(' ');
        return new Note(f[0] == "-" ? WatchTone.Rest : WatchTone.All.First(t => t.Name == f[0]).Code, int.Parse(f[1]));
    })]);
}
