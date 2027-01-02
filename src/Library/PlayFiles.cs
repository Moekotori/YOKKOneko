using System.Buffers;
using System.IO.Compression;
using System.Security.Cryptography;
using YokkoNeko.Core;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Storyboards;
using YokkoNeko.Import;

namespace YokkoNeko.Library;

public delegate void MixTrack(PlayChart chart, string[] paths, Stream wave, bool preview, CancellationToken token);

// Owns the selected difficulty's temporary audio and video across retries.
public sealed class PlayFiles : IDisposable
{
    public PlayChart Chart { get; }
    public string AudioPath { get; private set; } = "";
    public int VirtualDurationMs { get; private set; }
    public StoryVideo[] Videos { get; private set; } = [];
    public string? VideoPath => Videos.Length == 0 ? null : Videos[0].Path;
    public string[] SamplePaths { get; }
    public bool MusicRendered { get; private set; }
    // The scene takes ownership before decoding, so a retry retains only GPU textures.
    private byte[]?[] images = [];
    public byte[]?[] TakeStoryboardImages()
    {
        var result = images;
        images = [];
        return result;
    }
    private readonly TrackFiles temporary = new();

    private PlayFiles(PlayChart chart)
    {
        Chart = chart;
        SamplePaths = new string[chart.Samples.Files.Length];
        Array.Fill(SamplePaths, "");
    }

    internal static bool IsAudio(string path) => IsAudioExtension(Path.GetExtension(path.AsSpan()));

    internal static bool IsAudioExtension(ReadOnlySpan<char> extension) =>
        extension.Equals(".ogg", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".wav", StringComparison.OrdinalIgnoreCase);

    internal static string TrackName(IndexedChart chart) => chart.Source == ChartSource.Lazer
        ? chart.Metadata.AudioName ?? "" : chart.Audio!.Entry ?? chart.Audio.Path;

    // Only an explicit osu! AudioFilename may use the audio stream of a video.
    // Never infer a soundtrack from a background video or a sample filename.
    internal static bool SupportsTrack(IndexedChart chart)
    {
        if (chart.Audio == null) return false;
        string name = TrackName(chart);
        return IsAudio(name) || chart.Metadata.Format == ChartFormat.OsuMania && OperatingSystem.IsWindows() &&
            name.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase);
    }

    // Like lazer's WorkingBeatmap, a missing track still has a clock. Leave the
    // original reference intact so a later scan can pick up the restored file.
    public static bool IsVirtual(IndexedChart chart) => chart.Metadata.Format == ChartFormat.O2Jam && chart.Audio == null ||
        chart.Metadata.Format == ChartFormat.OsuMania &&
        (chart.Audio == null || string.IsNullOrWhiteSpace(chart.Metadata.AudioName) ||
         string.Equals(chart.Metadata.AudioName, "virtual", StringComparison.OrdinalIgnoreCase));

    // The watcher can still be reconciling a removed loose file or lazer blob.
    // Check only on the opening worker, never while building or browsing the list.
    internal static bool NeedsVirtualClock(IndexedChart chart) => IsVirtual(chart) ||
        chart.Metadata.Format == ChartFormat.OsuMania && chart.Audio is { Entry: null } audio && !File.Exists(audio.Path);

    internal static int VirtualLength(PlayChart notes) => Math.Max(0, notes.EndMs - notes.StartMs) + 1000;

    internal static bool SupportsLayout(IndexedChart chart) =>
        chart.Metadata is { Format: ChartFormat.O2Jam, Keys: 7, NoteCount: > 0 } ||
        chart.Metadata is { Format: ChartFormat.Djmax, Keys: 4 or 5 or 6 or 7 or 8 or 10, NoteCount: > 0 } ||
        chart.Metadata is { Format: ChartFormat.Bms, Keys: 4 or 5 or 7 or 9 or 10 or 14, NoteCount: > 0, HasBmsSamples: true } ||
        chart.Metadata is { Format: ChartFormat.OsuMania or ChartFormat.Etterna, Keys: int keys, HasScratch: false, NoteCount: not 0 } &&
            ChartMetadata.PlayableManiaKeys(keys) ||
        chart.Metadata is { Format: ChartFormat.Malody or ChartFormat.Quaver,
            Keys: 4 or 7, HasScratch: false, NoteCount: not 0 };

    public static bool Supported(IndexedChart chart) => SupportsLayout(chart) &&
        (chart.UsesSampleTrack || IsVirtual(chart) || SupportsTrack(chart));

    // Preview only needs the timeline. Do not extract the soundtrack or any hit samples.
    public static PlayChart ReadNotes(IndexedChart chart, CancellationToken token, bool autoScratch = false,
        bool analysisOnly = false)
    {
        token.ThrowIfCancellationRequested();
        using var file = File.OpenRead(chart.File.Path);
        using var archive = ChartArchive.Open(file, chart.File, token);
        return ReadNotes(chart, file, archive, token, autoScratch: autoScratch, analysisOnly: analysisOnly);
    }

    // Check one downloaded difficulty without extracting a soundtrack or mixing BMS on disk.
    internal static bool HasPackedMusic(IndexedChart chart, CancellationToken token) =>
        ReadWithMusic(chart, token) != null;

    internal static PlayChart? ReadWithMusic(IndexedChart chart, CancellationToken token)
    {
        using var file = File.OpenRead(chart.File.Path);
        using var archive = ChartArchive.Open(file, chart.File, token);
        var notes = ReadNotes(chart, file, archive, token);
        if (IsVirtual(chart)) return notes;
        if (chart.UsesOjm) return Readable(Find(archive, chart.Audio!)) ? notes : null;
        if (!chart.UsesSampleTrack) return Readable(Find(archive, chart.Audio!)) ? notes : null;
        var assets = new PlayAssets(chart, archive, token);
        if (chart.Metadata.Format == ChartFormat.Bms)
        {
            if (BmsSampleBank.Complete(assets, notes.Samples.Files, token)) return notes;
            using var bank = BmsSampleBank.Find(chart, notes.Samples.Files, token);
            return bank == null ? null : notes;
        }
        foreach (string raw in notes.Samples.Files)
        {
            token.ThrowIfCancellationRequested();
            foreach (string name in SampleNames(raw, true))
            {
                var asset = assets.Resolve(name);
                if (Readable(asset.Member) || asset.Path is { } path && new FileInfo(path) is { Exists: true, Length: > 0 })
                    return notes;
            }
        }
        return null;
    }

    private static bool Readable(ZipArchiveEntry? entry)
    {
        if (entry is not { Length: > 0 and <= 256 * 1024 * 1024 }) return false;
        using var input = entry.Open();
        return input.ReadByte() >= 0;
    }

    private static ZipArchiveEntry? Find(ZipArchive? archive, LibraryFile source) =>
        archive?.GetEntry(source.Entry!) ??
        (archive == null ? null : throw new InvalidDataException("issue.library.archive_changed"));

    private static PlayChart ReadNotes(IndexedChart chart, Stream file, ZipArchive? archive, CancellationToken token,
        PlayAssets? assets = null, bool storyboard = false, bool autoScratch = false, bool video = false,
        bool analysisOnly = false) =>
        ReadVerified(chart, file, archive, token, bytes =>
            ChartReader.ReadPlayable(bytes, chart.Extension, chart.Metadata.DifficultyIndex, token,
                assets?.SharedStoryboard(token) ?? default, readStoryboard: storyboard, autoScratch: autoScratch,
                resolveBga: assets != null && chart.Metadata.Format == ChartFormat.Bms ? assets.ResolveBga : null,
                fileName: chart.File.Entry ?? chart.File.Path, readVideo: video,
                analysisOnly: analysisOnly, expectedNotes: chart.Metadata.NoteCount ?? 0));

    // The search worker never extracts media or opens the audio and video decoders.
    internal static (bool Storyboard, bool Video) InspectVisuals(IndexedChart chart, CancellationToken token)
    {
        if (chart.Metadata.Format is not (ChartFormat.OsuMania or ChartFormat.Bms) &&
            ChartReader.BackgroundMovie(chart.Metadata) == null) return default;
        using var file = File.OpenRead(chart.File.Path);
        using var archive = ChartArchive.Open(file, chart.File, token);
        var assets = new PlayAssets(chart, archive, token);
        if (chart.Metadata.Format == ChartFormat.OsuMania)
            return ReadVerified(chart, file, archive, token, bytes => ChartReader.InspectOsuVisuals(bytes,
                assets.SharedStoryboard(token), chart.Metadata.AudioName, assets.HasVideo, token));
        if (ChartReader.BackgroundMovie(chart.Metadata) is { } movie) return (false, assets.HasVideo(movie));
        var bga = ReadNotes(chart, file, archive, token, assets, video: true).Storyboard;
        return (false, bga?.Videos.Any(v => assets.HasVideo(v.Path)) == true);
    }

    private delegate T ParseChart<T>(ReadOnlySpan<byte> bytes);
    private static T ReadVerified<T>(IndexedChart chart, Stream file, ZipArchive? archive, CancellationToken token,
        ParseChart<T> parse)
    {
        var entry = Find(archive, chart.File);
        long length = entry?.Length ?? file.Length;
        if (length is <= 0 or > ChartIndexer.MaxChartBytes) throw new InvalidDataException("issue.library.file_size");
        using var member = entry?.Open();
        var buffer = ArrayPool<byte>.Shared.Rent((int)length);
        try
        {
            var bytes = buffer.AsSpan(0, (int)length);
            for (int pos = 0; pos < bytes.Length; pos += 65536)
            {
                token.ThrowIfCancellationRequested();
                (member ?? file).ReadExactly(bytes.Slice(pos, Math.Min(65536, bytes.Length - pos)));
            }
            token.ThrowIfCancellationRequested();
            // stable database summaries only carry osu!'s MD5 until the difficulty is opened.
            var digest = chart.Sha256 != null ? SHA256.HashData(bytes) : MD5.HashData(bytes);
            if (!Convert.ToHexString(digest).Equals(chart.Sha256 ?? chart.OsuMd5, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("issue.library.changed");
            return parse(bytes);
        }
        finally { ArrayPool<byte>.Shared.Return(buffer); }
    }

    public static PlayFiles Open(IndexedChart chart, CancellationToken token, bool storyboard = true,
        MixTrack? mix = null, bool preview = false, bool autoScratch = false, bool? video = null)
    {
        token.ThrowIfCancellationRequested();
        if (!Supported(chart)) throw new InvalidDataException("issue.library.audio_chart");
        using var file = File.OpenRead(chart.File.Path);
        using var archive = ChartArchive.Open(file, chart.File, token);
        // Disabling the visual layer must not silence samples authored in the shared script.
        PlayAssets? assets = chart.UsesSampleTrack && !chart.UsesOjm || chart.Metadata.Format == ChartFormat.OsuMania
            ? new(chart, archive, token) : null;
        var notes = ReadNotes(chart, file, archive, token, assets, storyboard, autoScratch, video ?? storyboard);
        var audio = chart.Audio!;
        var result = new PlayFiles(notes);
        try
        {
            if (chart.UsesOjm)
            {
                var entry = Find(archive, audio);
                using var bank = entry?.Open() ?? File.OpenRead(audio.Path);
                result.ResolveOjm(bank, entry?.Length ?? bank.Length, token);
            }
            else if (chart.UsesSampleTrack)
            {
                using var bank = chart.BmsBanks != null && !BmsSampleBank.Complete(assets!, notes.Samples.Files, token)
                    ? BmsSampleBank.Find(chart, notes.Samples.Files, token) : null;
                result.ResolveSamples(bank?.Source ?? chart, bank?.Assets ?? assets!, token);
            }
            // Some DJMAX exports contain only the full mix. Use it if no instrument resolved.
            bool standalone = chart.Metadata.Format == ChartFormat.Djmax && chart.Audio != null &&
                IsAudio(TrackName(chart)) && !result.SamplePaths.Any(p => p.Length > 0);
            if (chart.UsesSampleTrack && !standalone)
            {
                result.PrepareMusic(mix, preview, token);
            }
            else if (NeedsVirtualClock(chart)) result.VirtualDurationMs = VirtualLength(notes);
            else if (chart.Source == ChartSource.Local) result.AudioPath = audio.Path;
            else
            {
                var song = Find(archive, audio);
                using var input = song?.Open() ?? File.OpenRead(audio.Path);
                long lengthBytes = song?.Length ?? input.Length;
                result.AudioPath = result.temporary.Extract(input, lengthBytes, chart, token);
            }
            if (!chart.UsesSampleTrack && chart.Metadata.Format != ChartFormat.O2Jam && result.SamplePaths.Length > 0)
                result.ResolveSamples(chart, assets ??= new PlayAssets(chart, archive, token), token);
            if (notes.Storyboard is { } board)
            {
                assets ??= new PlayAssets(chart, archive, token);
                result.images = assets.ReadImages(board, token);
                if (board.Videos.Length > 0) result.Videos = assets.OpenVideos(board, result.temporary, result.AudioPath, token);
            }
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    private void PrepareMusic(MixTrack? mix, bool preview, CancellationToken token)
    {
        if (!SamplePaths.Any(p => p.Length > 0))
            throw new InvalidDataException("issue.library.bms_samples");
        var samples = Chart.Samples;
        if (!preview && samples.Cues is [{ At: 0 } cue] &&
            samples.Layers[cue.Layer - 1] is { Slice: 0, Next: 0, Volume: 100 } &&
            SamplePaths[samples.Layers[cue.Layer - 1].File] is { Length: > 0 } single)
            AudioPath = single;
        else if (mix != null)
            AudioPath = temporary.Wave(stream => mix(Chart, SamplePaths, stream, preview, token));
        else
        {
            // Readers without an offline mixer can still schedule cues on the runtime music bus.
            AudioPath = temporary.SilentWave(Chart.EndMs);
            return;
        }
        MusicRendered = true;
        // Background-only files must not consume space in the real-time hit bank.
        var required = new bool[SamplePaths.Length];
        if (samples.MineLayer > 0) required[samples.Layers[samples.MineLayer - 1].File] = true;
        foreach (var change in samples.KeyChanges)
            if (change.Layer > 0) required[samples.Layers[change.Layer - 1].File] = true;
        for (int lane = 0; lane < Chart.Keys; lane++)
            foreach (ref readonly var note in Chart.Lane(lane))
                for (int layer = note.Sample.Layer; layer > 0; layer = samples.Layers[layer - 1].Next)
                    required[samples.Layers[layer - 1].File] = true;
        for (int i = 0; i < required.Length; i++)
            if (!required[i]) SamplePaths[i] = "";
    }

    private void ResolveOjm(Stream input, long bytes, CancellationToken token)
    {
        var names = Chart.Samples.Files;
        var slots = new Dictionary<string, int>(names.Length, StringComparer.Ordinal);
        for (int i = 0; i < names.Length; i++) slots.Add(names[i], i);
        new OjmBank(input, bytes, token).Read(slots.ContainsKey, (key, extension) =>
        {
            slots.Remove(key, out int index);
            return temporary.Create(extension, out SamplePaths[index]);
        });
        if (slots.Count > 0 || names.Length == 0) throw new InvalidDataException("issue.audio.ojm");
    }

    private void ResolveSamples(IndexedChart chart, PlayAssets assets, CancellationToken token)
    {
        var names = Chart.Samples.Files;
        bool byStem = chart.UsesSampleTrack || chart.Metadata.Format is ChartFormat.OsuMania or ChartFormat.Etterna;
        long budget = (chart.UsesSampleTrack ? 256L : 64L) << 20;
        for (int i = 0; i < names.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            foreach (string name in SampleNames(names[i], byStem))
            {
                try
                {
                    var (entry, path) = assets.Resolve(name);
                    if (entry == null && path == null) continue;
                    long length = entry?.Length ?? new FileInfo(path!).Length;
                    if (length <= 0 || length > budget || !chart.UsesSampleTrack && length > 16 * 1024 * 1024) continue;
                    budget -= length;
                    if (chart.Source == ChartSource.Local) SamplePaths[i] = path!;
                    else
                    {
                        using var input = entry?.Open() ?? File.OpenRead(path!);
                        SamplePaths[i] = temporary.Copy(input, length, name, token);
                    }
                    break;
                }
                catch (Exception e) when (ScanBuilder.FileError(e)) { /* Optional. Keep the skin fallback. */ }
            }
        }
    }

    internal static IEnumerable<string> SampleNames(string raw, bool byStem)
    {
        if (LibraryPaths.RelativeName(raw) is not { } name) yield break;
        if (IsAudio(name)) yield return name;
        else if (Path.HasExtension(name) && !name.EndsWith(".flac", StringComparison.OrdinalIgnoreCase)) yield break;
        if (!byStem) yield break;
        // BMS packs often transcode WAV to OGG without changing the chart.
        foreach (string extension in new[] { ".wav", ".ogg", ".mp3" })
            if (!name.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                yield return Path.ChangeExtension(name, extension);
    }

    public void Dispose()
    {
        images = [];
        temporary.Dispose();
    }
}
