using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using YokkoNeko.Core.Editing;
using YokkoNeko.Import;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Library.Editing;

// Never modify a library member or reuse an archive member name as an output path.
public sealed class DraftProject : IDisposable
{
    public ChartDraft Draft { get; }
    public string AudioPath { get; }
    public int VirtualDurationMs => lease?.VirtualDurationMs ?? 0;
    public bool Restored { get; }
    private readonly PlayFiles? lease;
    private readonly string file;
    private sealed record Saved(int Version, DraftData Data);

    private DraftProject(string directory, string key, string audio, Func<ChartDraft> create, PlayFiles? lease)
    {
        this.lease = lease;
        file = Path.Combine(directory, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))) + ".json");
        AudioPath = audio;
        var source = new FileInfo(file);
        if (source.Exists)
        {
            if (source.Length > 32 * 1024 * 1024 ||
                JsonSerializer.Deserialize<Saved>(File.ReadAllBytes(file)) is not { Version: 1, Data: not null } saved)
                throw new InvalidDataException("issue.edit.read");
            Draft = new ChartDraft(saved.Data);
            Restored = true;
        }
        else Draft = create();
    }

    public static DraftProject New(string folder, string path, int keys, double bpm, string title)
    {
        var file = new FileInfo(path);
        if (!file.Exists || !PlayFiles.IsAudio(file.Name) || file.Length is <= 0 or > 256 * 1024 * 1024)
            throw new InvalidDataException("issue.edit.audio");
        using var stream = file.OpenRead();
        string key = "audio-" + Convert.ToHexString(SHA256.HashData(stream)) + "-" + keys;
        return new(folder, key, file.FullName,
            () => new(new(keys, title, "Unknown", "Edit", bpm, 0, [])), null);
    }

    public static DraftProject Edit(string folder, IndexedChart source, CancellationToken token, MixTrack? mix = null)
    {
        var files = PlayFiles.Open(source, token, storyboard: false, mix: mix, autoScratch: true);
        try
        {
            var m = source.Metadata;
            return new(folder, "chart-" + SongHistory.Identity(source), files.AudioPath, () =>
                ChartDraft.FromChart(files.Chart, m.TitleUnicode ?? m.Title, m.ArtistUnicode ?? m.Artist,
                    m.Difficulty + " Edit"), files);
        }
        catch { files.Dispose(); throw; }
    }

    public void Save(DraftData snapshot)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var writer = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(writer, new Saved(1, snapshot));
                writer.Flush(true);
            }
            File.Move(temp, file, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public string Export(string folder, DraftData snapshot, CancellationToken token = default)
    {
        if (snapshot.Notes.Length == 0) throw new InvalidDataException("issue.edit.empty");
        var data = new ChartDraft(snapshot).Capture();
        if (VirtualDurationMs == 0 && !PlayFiles.IsAudio(AudioPath)) throw new InvalidDataException("issue.edit.export");
        string song = VirtualDurationMs > 0 ? "virtual" : "song" + Path.GetExtension(AudioPath).ToLowerInvariant();
        byte[] chart = Encode(data, song);
        if (chart.Length > ChartIndexer.MaxChartBytes ||
            ChartReader.ReadPlayable(chart, ".osu", token).Count != data.Notes.Length)
            throw new InvalidDataException("issue.edit.verify");
        Directory.CreateDirectory(folder);
        string suffix = Guid.NewGuid().ToString("N")[..10];
        string final = Path.Combine(folder, $"Neko-{data.Keys}K-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{suffix}.osz");
        string temp = final + ".tmp";
        try
        {
            using (var stream = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                using (var output = archive.CreateEntry("chart.osu", CompressionLevel.Fastest).Open()) output.Write(chart);
                if (VirtualDurationMs == 0)
                {
                    using var audio = File.OpenRead(AudioPath);
                    if (audio.Length is <= 0 or > 256 * 1024 * 1024) throw new InvalidDataException("issue.edit.size");
                    using var copy = archive.CreateEntry(song, CompressionLevel.NoCompression).Open();
                    var buffer = new byte[81920];
                    int read;
                    while ((read = audio.Read(buffer)) > 0)
                    {
                        token.ThrowIfCancellationRequested();
                        copy.Write(buffer, 0, read);
                    }
                }
            }
            File.Move(temp, final);
            return final;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private static byte[] Encode(DraftData data, string song)
    {
        var writer = new StringBuilder();
        writer.AppendLine("osu file format v14").AppendLine().AppendLine("[General]")
            .Append("AudioFilename: ").AppendLine(song).AppendLine("Mode: 3")
            .AppendLine().AppendLine("[Metadata]").Append("Title:").AppendLine(data.Title)
            .Append("Artist:").AppendLine(data.Artist).AppendLine("Creator:YOKKO Neko")
            .Append("Version:").AppendLine(data.Name).AppendLine().AppendLine("[Difficulty]")
            .Append("CircleSize:").AppendLine(data.Keys.ToString(CultureInfo.InvariantCulture))
            .AppendLine("OverallDifficulty:5").AppendLine().AppendLine("[TimingPoints]")
            .Append(data.Offset.ToString(CultureInfo.InvariantCulture)).Append(',')
            .Append((60000d / data.Bpm).ToString("0.############", CultureInfo.InvariantCulture))
            .AppendLine(",4,1,0,100,1,0").AppendLine().AppendLine("[HitObjects]");
        foreach (var note in data.Notes)
        {
            int x = (note.Lane * 2 + 1) * 256 / data.Keys;
            writer.Append(x).Append(",192,").Append(note.Start);
            if (note.End != note.Start) writer.Append(",128,0,").Append(note.End).Append(':');
            else writer.Append(",1,0,");
            writer.AppendLine("0:0:0:0:");
        }
        return Encoding.UTF8.GetBytes(writer.ToString());
    }

    public void Dispose() => lease?.Dispose();
}
