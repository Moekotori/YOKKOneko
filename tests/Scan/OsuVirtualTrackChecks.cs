using YokkoNeko.Library;

internal static class OsuVirtualTrackChecks
{
    public static async Task Run(string directory, string mania)
    {
        string path = Path.Combine(directory, "map.osu");
        string hit = Path.Combine(directory, "hit.wav");
        string cue = Path.Combine(directory, "cue.ogg");
        File.WriteAllBytes(hit, [1]);
        File.WriteAllBytes(cue, [2]);
        foreach (string header in new[] { "", "AudioFilename:", "AudioFilename: virtual", "AudioFilename: missing.ogg" })
        {
            File.WriteAllText(path, mania.Replace("AudioFilename: music.ogg", header)
                .Replace("[Events]", "[Events]\nSample,600,0,\"cue.ogg\",80")
                .Replace("500,1,0,0:0:0:0:", "500,1,0,0:0:0:0:hit.wav"));
            var map = (await ChartScanner.ScanAsync(path)).Charts.Single();
            if (!PlayFiles.Supported(map) || TrackFiles.PreviewSource(map) != map.File)
                throw new Exception("virtual selection " + header);
            var (audio, lease, length) = TrackFiles.OpenPreview(map, (_, _, _, _, _) => throw new Exception("mix"), default);
            using (lease)
            using (var play = PlayFiles.Open(map, default, storyboard: false))
            {
                if (audio != "" || play.AudioPath != "" || length != 2000 || play.VirtualDurationMs != length ||
                    TrackFiles.PreviewStart(map, length) != 1234 || TrackFiles.PreviewStart(map, 1000) != 400 ||
                    !play.SamplePaths.Contains(hit) || !play.SamplePaths.Contains(cue) || play.Chart.Samples.Cues.Length != 1)
                    throw new Exception("missing virtual clock or independent samples " + header);
            }
        }
        File.AppendAllText(path, "\n192,192,999999999,5,0,0:0:0:0:");
        var sparse = (await ChartScanner.ScanAsync(path)).Charts.Single();
        using var longMap = PlayFiles.Open(sparse, default);
        if (longMap.Chart.EndMs != 999999999 || longMap.VirtualDurationMs != 1000000499 ||
            longMap.Chart.Count != 3 || longMap.Chart.Timing.HasExplicitBars ||
            longMap.Chart.Timing.NextBar(999_990_001) != 999_992_000)
            throw new Exception("sparse timeline changed or expanded");
        string music = Path.Combine(directory, "missing.ogg");
        File.WriteAllBytes(music, [1]);
        var restored = (await ChartScanner.ScanAsync(path)).Charts.Single();
        if (PlayFiles.IsVirtual(restored) || restored.Audio?.Path != music)
            throw new Exception("restored audio did not take over");
        File.Delete(music);
        using var removed = PlayFiles.Open(restored, default);
        if (removed.VirtualDurationMs != longMap.VirtualDurationMs)
            throw new Exception("lost clock while waiting for the watcher");
    }
}
