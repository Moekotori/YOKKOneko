namespace YokkoNeko.Import;

// The loader and the cut compiler must agree after a pack has been transcoded.
public static class BgaMedia
{
    public const int MaxVideoPaths = 256;
    private static readonly string[] Movies = [".mp4", ".webm", ".mpg", ".mpeg", ".avi", ".m4v", ".mov",
        ".wmv", ".asf", ".mkv", ".flv", ".ogv", ".m1v", ".m2v", ".mpe"];
    private static readonly string[] Pictures = [".png", ".bmp", ".jpg", ".jpeg", ".webp", ".gif"];

    public static bool IsVideo(string path) => Movies.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static IEnumerable<string> Candidates(string path)
    {
        string extension = Path.GetExtension(path);
        bool video = IsVideo(path);
        if (video || Pictures.Contains(extension, StringComparer.OrdinalIgnoreCase)) yield return path;
        else if (extension.Length != 0) yield break;
        foreach (string suffix in video ? Movies : Pictures)
            if (!extension.Equals(suffix, StringComparison.OrdinalIgnoreCase)) yield return Path.ChangeExtension(path, suffix);
        if (extension.Length == 0)
            foreach (string suffix in Movies) yield return path + suffix;
    }
}
