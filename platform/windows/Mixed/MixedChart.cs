using System.Globalization;
using System.Text;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Windows.Mixed;

// Serialize only transformed, playable keys. No filenames, external events,
// hit samples or beatmap identifiers are sent to the estimator.
internal sealed record MixedChart(int Keys, string Text, double Rate, string? OdFlag, bool Classic)
{
    public static MixedChart? Prepare(PlayChart chart, ManiaModSet mods, CancellationToken token)
    {
        int keys = chart.Bms == default ? chart.Keys : chart.Bms.Keys;
        if (keys is not (4 or 7) || chart.Count > 60_000) return null;
        int first = chart.Bms.Manual ? chart.Bms.FirstKey : 0;
        if (first + keys > chart.Keys) return null;
        var ramp = mods.HasTimeRamp ? ChartRampTimes.Build(chart, mods, token) : null;
        double rate = ramp == null ? mods.PlaybackRate : 1;
        int origin = Math.Min(0, chart.StartMs);
        int Time(int ms) => ramp == null ? ms - origin : ramp[ms];
        var text = new StringBuilder(128 + 26 * chart.Count);
        text.Append("osu file format v14\n[General]\nMode:3\n[Difficulty]\nCircleSize:").Append(keys)
            .Append("\nOverallDifficulty:").Append(chart.OverallDifficulty.ToString(CultureInfo.InvariantCulture))
            .Append("\n[HitObjects]\n");
        Span<int> cursor = stackalloc int[keys];
        cursor.Clear();
        int heads = 0;
        while (true)
        {
            if ((heads & 1023) == 0) token.ThrowIfCancellationRequested();
            int at = int.MaxValue;
            for (int lane = 0; lane < keys; lane++)
            {
                var column = chart.Lane(first + lane);
                if (cursor[lane] < column.Length) at = Math.Min(at, column[cursor[lane]].StartMs);
            }
            if (at == int.MaxValue) break;
            for (int lane = 0; lane < keys; lane++)
            {
                var column = chart.Lane(first + lane);
                int end = -1;
                while (cursor[lane] < column.Length && column[cursor[lane]].StartMs == at)
                {
                    ref readonly var note = ref column[cursor[lane]++];
                    if (note.Kind is NoteKind.Mine or NoteKind.Lift) continue;
                    end = Math.Max(end, Time(note.EndMs));
                }
                if (end < 0) continue;
                // Limit dense per-millisecond arrays even for corrupt, sparse maps.
                if (end / rate > 1_800_000) return null;
                int start = Time(at);
                text.Append((2 * lane + 1) * 256 / keys).Append(",192,").Append(start);
                if (end > start) text.Append(",128,0,").Append(end).Append(":0:0:0:0:\n");
                else text.Append(",1,0,0:0:0:0:\n");
                heads++;
            }
        }
        string? od = mods.Contains(ManiaModId.HardRock) ? "HR" : mods.Contains(ManiaModId.Easy) ? "EZ"
            : mods.DifficultyAdjustOverallDifficulty?.ToString(CultureInfo.InvariantCulture);
        return heads < 8 ? null : new(keys, text.ToString(), rate, od, mods.Contains(ManiaModId.Classic));
    }
}
