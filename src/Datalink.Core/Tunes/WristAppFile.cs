using System.Text;
using Datalink.Core.Protocol;

namespace Datalink.Core.Tunes;

/// <summary>
/// A WristApp (.ZAP file): text fields that each end with a "not" sign. For each watch there is a device name followed
/// by the program in hex, and for the Note app also the text it shows.
/// </summary>
public sealed record WristAppFile(string Name, string Description, byte[] Code150, byte[] Code150s, string? DefaultText)
{
    const byte TextEnd = 0x3f;
    public const int MaxText = 255;

    /// <summary>True for the Note app, whose text can be changed before sending.</summary>
    public bool HasText => DefaultText != null;

    public static WristAppFile Load(string path)
    {
        string content = Encoding.Latin1.GetString(File.ReadAllBytes(path));
        var fields = new List<string>();
        for (int at = 0; at < content.Length;)
        {
            int end = content.IndexOf((char)0xAC, at);   // the field's end; a comment may follow on the same line
            if (end < 0) break;
            fields.Add(content[at..end].Trim());
            int line = content.IndexOf((char)10, end);
            if (line < 0) break;
            at = line + 1;
        }
        int a = fields.IndexOf("Timex Data Link 150 Watch"), b = fields.FindIndex(f => f.Equals("Timex Data Link 150s Watch", StringComparison.OrdinalIgnoreCase));
        if (fields.Count < 5 || !fields[0].StartsWith("TDL") || a < 0 || b < 0 || b + 1 >= fields.Count)
            throw new DatalinkException("This is not a valid WristApp file.");
        try
        {
            string? text = a + 4 < fields.Count && fields[a + 3] == "1" ? fields[a + 4] : null;
            return new(fields[1], fields[3], Convert.FromHexString(fields[a + 1]), Convert.FromHexString(fields[b + 1]), text);
        }
        catch (FormatException) { throw new DatalinkException("This WristApp file is damaged."); }
    }

    /// <summary>The program for a watch, with the Note app's text replaced if one is given.</summary>
    public byte[] CodeFor(WatchModel model, string? text = null)
    {
        byte[] code = model == WatchModel.Datalink150s ? Code150s : Code150;
        if (DefaultText == null || string.IsNullOrWhiteSpace(text)) return code;
        // The text is the last thing in the program: one code per character, then the terminator.
        int start = code.Length - 1 - DefaultText.Length;
        return [.. code[..start], .. WatchEncoding.Encode(text.ReplaceLineEndings(" "), WatchEncoding.Chars, MaxText), TextEnd];
    }
}
