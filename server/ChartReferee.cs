using System.Security.Cryptography;
using System.Text;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Import;
using YokkoNeko.Runtime.Online;

namespace YokkoNeko.Server;

internal sealed record Contest(string Title, string ChartId, string BoardKey, string Label,
    PlayChart Chart, ManiaModSet Mods, JudgementProfile Judge);

// Only chart files installed by the operator define gameplay. The client never supplies points or chart bodies.
internal sealed class ChartReferee
{
    private readonly Dictionary<string,(PlayChart Chart, string Title)> charts = new(StringComparer.Ordinal);
    private readonly Dictionary<string,(PlayChart Chart, string Title)> automatic = new(StringComparer.Ordinal);
    public int Count => charts.Count;
    internal string[] EventCharts(int keys) => charts.Where(pair => pair.Value.Chart.Keys == keys &&
        !pair.Value.Chart.Bms.Manual).Select(pair => pair.Key).Order(StringComparer.Ordinal).ToArray();

    public ChartReferee(string root)
    {
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException("Missing chart folder: " + root);
        foreach (string path in Directory.EnumerateFiles(root, "*", new EnumerationOptions
        {
            RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint,
            MaxRecursionDepth = 12, IgnoreInaccessible = true
        }))
        {
            string ext = Path.GetExtension(path);
            if (!ChartReader.IsPlayableFormat(ext) || new FileInfo(path).Length is <= 0 or > 16 * 1024 * 1024) continue;
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                foreach (var data in ChartReader.ReadAll(bytes, ext).Where(x => x.PlayKeys is 4 or 7 || x.Format == ChartFormat.Bms))
                {
                    var digest = data.Format == ChartFormat.OsuMania ? MD5.HashData(bytes) : SHA256.HashData(bytes);
                    string id = Convert.ToHexString(digest) + "-" + data.DifficultyIndex;
                    var chart = ChartReader.ReadPlayable(bytes, ext, data.DifficultyIndex, readStoryboard: false);
                    string mode = chart.Bms == default ? $"{data.PlayKeys}K" : chart.Bms.Label;
                    if (!charts.TryAdd(id, (chart, $"{data.Title} / {mode} / {data.Difficulty}")) ||
                        !data.Bms(automatic: true).Automatic) continue;
                    var auto = ChartReader.ReadPlayable(bytes, ext, data.DifficultyIndex,
                        readStoryboard: false, autoScratch: true);
                    automatic.Add(id, (auto, $"{data.Title} / {auto.Bms.Label} / {data.Difficulty}"));
                }
            }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or FormatException or IOException)
            {
                Console.Error.WriteLine("Skipped chart {0}: {1}", Path.GetFileName(path), e.Message);
            }
        }
    }

    public Contest Resolve(MatchRules? requested)
    {
        if (requested?.Chart == null || !charts.TryGetValue(requested.Chart, out var mapped))
            throw new Rejected("unknown_chart", 404);
        if (requested.AutoScratch && !automatic.TryGetValue(requested.Chart, out mapped))
            throw new Rejected("rules");
        if (requested.Judge == null || !requested.Judge.IsValid() || requested.Mods?.Mods is not { Count: <= 32 })
            throw new Rejected("rules");
        var mods = ManiaModConfigurationCodec.Restore(requested.Mods);
        if (MatchRules.Restriction(mods, mapped.Chart.ScrollProfile.SuppressedBy(mods)) is { } reason)
            throw new Rejected(reason);
        var profile = requested.Judge.ForChart(mapped.Chart.HasMines);
        var rules = new JudgementRules(profile, mapped.Chart.OverallDifficulty, mods, mapped.Chart.ChargeNotes);
        string key = requested.Chart + "\n" + rules.Fingerprint + "\n" + mods.Fingerprint;
        if (mapped.Chart.Bms.Manual) key += "\nSCR";
        if (mapped.Chart.Bms.Automatic) key += "\nAUTO-SCR";
        string label = (rules.Label + " " + string.Join(" ", mods.DisplayLabels)).Trim();
        if (mapped.Chart.Bms.HasScratch) label += " · " + mapped.Chart.Bms.Label;
        return new(mapped.Title, requested.Chart, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))),
            label, mapped.Chart, mods, profile);
    }

    public static Standing Verify(string player, Contest contest, PlayInput[] inputs, CancellationToken token)
    {
        if (inputs == null || inputs.Length > Math.Min(200000, contest.Chart.Count * 32 + 8192))
            throw new Rejected("trace");
        var chart = ManiaBeatmapModTransformer.Apply(contest.Chart, contest.Mods);
        var judge = new Judgement(chart, contest.Mods, contest.Judge);
        foreach (ref readonly var edge in inputs.AsSpan())
        {
            token.ThrowIfCancellationRequested();
            if ((uint)edge.Lane >= chart.Keys || !double.IsFinite(edge.TimeMs) ||
                edge.TimeMs < -15000 || edge.TimeMs < judge.TimeMs || edge.TimeMs > chart.EndMs + 60000)
                throw new Rejected("trace");
            if (edge.RegripCode == 0) judge.Apply(edge);
            else
            {
                if (edge.Down || edge.Lane != 0 || (uint)edge.RegripCode > (1 << chart.Keys)) throw new Rejected("trace");
                judge.Advance(edge.TimeMs);
                judge.Resume(edge.RegripCode - 1);
            }
            if (judge.Failed) throw new Rejected("failed");
        }
        judge.Advance(Math.Max(judge.TimeMs, chart.EndMs + 10000d));
        if (judge.Failed || judge.Result.Count != judge.Total) throw new Rejected("failed");
        return new(player, judge.Score, judge.Result.Accuracy, judge.Result.MaxCombo);
    }
}
