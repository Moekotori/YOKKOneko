using System.Text.Json;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library.Selection;

// Sparse counts on chart time. No replay, score or unbounded list per restart.
public sealed class AttemptHeat(string directory)
{
    private const int BucketMs = 500;
    public readonly record struct Counts(int Failures, int Retries);
    private string FileFor(string identity, int keys) =>
        Path.Combine(directory, "attempts", $"{Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(identity))}.{keys}.json");

    private static Dictionary<int, Counts> Read(string file) =>
        File.Exists(file) ? JsonSerializer.Deserialize<Dictionary<int, Counts>>(File.ReadAllBytes(file)) ?? [] : [];

    internal void Append(string identity, int keys, int timeMs, bool failed)
    {
        string file = FileFor(identity, keys);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var history = Read(file);
        int bin = timeMs / BucketMs;
        var old = history.GetValueOrDefault(bin);
        history[bin] = failed ? old with { Failures = old.Failures + 1 } : old with { Retries = old.Retries + 1 };
        File.WriteAllBytes(file + ".tmp", JsonSerializer.SerializeToUtf8Bytes(history));
        File.Move(file + ".tmp", file, true);
    }

    public Counts[] Project(string identity, SectionStudy study)
    {
        var result = new Counts[study.Bins];
        foreach (var (bin, counts) in Read(FileFor(identity, study.Keys)))
        {
            double at = (bin + .5) * BucketMs;
            int i = Math.Clamp((int)Math.Floor((at - study.OriginMs) / study.StepMs), 0, study.Bins - 1);
            result[i] = new(result[i].Failures + counts.Failures, result[i].Retries + counts.Retries);
        }
        return result;
    }
}
