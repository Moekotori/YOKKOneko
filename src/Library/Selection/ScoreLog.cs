using System.Text;
using System.Text.Json;

namespace YokkoNeko.Library.Selection;

internal static class ScoreLog
{
    // Windows requires closing the original before replacement. Hold a separate
    // writer lock across that gap so a second instance cannot append into it.
    private static FileStream Lock(string path) => new(path + ".lock", FileMode.OpenOrCreate,
        FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);

    public static void Append(string path, LocalScore score)
    {
        var row = JsonSerializer.SerializeToUtf8Bytes(score);
        using var guard = Lock(path);
        // Isolate the next record even after a partial write or a missing final LF.
        using var output = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
        if (output.Length > 0)
        {
            output.Seek(-1, SeekOrigin.End);
            if (output.ReadByte() != '\n') output.WriteByte((byte)'\n');
        }
        output.Write(row);
        output.WriteByte((byte)'\n');
        output.Flush(true);
    }

    public static LocalScore? Parse(string line)
    {
        if (line.Length == 0) return null;
        try
        {
            return JsonSerializer.Deserialize<LocalScore>(line) is
                { Chart.Length: > 0, Accuracy: >= 0 and <= 1 } row ? row : null;
        }
        catch (JsonException) { return null; } // Keep torn lines isolated from other plays.
    }

    // Use the original chart-relative insertion order, never the visible rank.
    // Preserve unknown fields, unrelated charts and incomplete lines during replacement.
    public static void Remove(string path, LocalScore target, int ordinal, Action beforeCommit)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using var guard = Lock(path);
            using (var reader = new StreamReader(path, new UTF8Encoding(false, true)))
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(output) { NewLine = "\n" })
            {
                while (reader.ReadLine() is { } line)
                {
                    if (ordinal >= 0 && Parse(line) is { } row && row.Chart == target.Chart && ordinal-- == 0)
                    {
                        if (JsonSerializer.Serialize(row) != JsonSerializer.Serialize(target))
                            throw new IOException("Score changed on disk.");
                        continue;
                    }
                    writer.WriteLine(line);
                }
                if (ordinal >= 0) throw new IOException("Score no longer present.");
                writer.Flush();
                output.Flush(true);
            }
            beforeCommit();
            File.Move(temporary, path, true);
        }
        finally { File.Delete(temporary); }
    }
}
