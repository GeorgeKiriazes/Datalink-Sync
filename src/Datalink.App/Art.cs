using System.Reflection;

namespace Datalink.App;

/// <summary>Pictures built into the program. Whether they are the original Timex ones is decided at build time.</summary>
static class Art
{
    static readonly Dictionary<string, Bitmap> cache = [];

    public static Bitmap Get(string name)
    {
        if (cache.TryGetValue(name, out var bitmap)) return bitmap;
        using var stream = Open("art/" + name) ?? throw new InvalidOperationException($"Picture {name} is missing.");
        using var image = Image.FromStream(stream);
        return cache[name] = new Bitmap(image);
    }

    /// <summary>Draws at exact pixel size, whatever resolution the file claims.</summary>
    public static void Draw(Graphics g, Bitmap b, int x, int y) =>
        g.DrawImage(b, new Rectangle(x, y, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel);

    public static string? Text(string name)
    {
        using var stream = Open(name);
        return stream == null ? null : new StreamReader(stream, name == "zones" ? System.Text.Encoding.Latin1 : System.Text.Encoding.UTF8).ReadToEnd();
    }

    static Stream? Open(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
}
