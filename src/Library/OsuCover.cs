namespace YokkoNeko.Library;

// Fallback artwork when an osu! chart lacks a usable background event.
internal static class OsuCover
{
    private static readonly string[] Common = ["cover.jpg", "cover.png", "bg.jpg", "bg.png",
        "background.jpg", "background.png", "jacket.jpg", "jacket.png", "title.png", "title.bmp", "stage.bmp"];

    public static LibraryFile? Find(Func<string, LibraryFile?> resolve)
    {
        foreach (string name in Common)
            if (resolve(name) is { } image) return image;
        return null;
    }

    // -1: not an image, 0: image with no recognizable cover name.
    public static int Priority(string name)
    {
        if (Path.GetExtension(name).ToLowerInvariant() is not (".jpg" or ".jpeg" or ".png" or ".webp" or ".bmp"))
            return -1;
        var stem = Path.GetFileNameWithoutExtension(name).TrimStart('_').ToLowerInvariant();
        return stem switch
        {
            "cover" or "jacket" => 4,
            "bg" or "background" or "back" => 3,
            "title" or "stage" or "stagefile" or "album" => 2,
            _ when stem.EndsWith("_bg", StringComparison.Ordinal) || stem.EndsWith("_title", StringComparison.Ordinal)
                || stem.EndsWith("_album", StringComparison.Ordinal) => 1,
            _ => 0
        };
    }
}
