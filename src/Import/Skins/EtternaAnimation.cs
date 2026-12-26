using System.Globalization;
using System.Text.RegularExpressions;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

// Parse literal sprite descriptions. No Lua evaluation or filesystem calls.
internal static class EtternaAnimation
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.NonBacktracking | RegexOptions.CultureInvariant;
    private static readonly Regex Frames = new(@"\bFrame([0-9]{0,4})\s*=\s*([0-9]{1,4})\s*[,;]\s*Delay([0-9]{0,4})\s*=\s*([.0-9]{1,12})", Options);
    private static readonly Regex Linear = new(@"\bSprite\.LinearFrames\s*\(\s*(\d{1,4})\s*,\s*([.0-9]{1,12})\s*\)", Options);
    private static readonly Regex Stop = new(@"\b(?:loop|SetLooping)\s*(?:=|\()\s*false\b", Options);

    public static AtlasAnimation? Table(IniSection section)
    {
        var values = new List<(int, double)>();
        for (int n = 0; n < 256; n++)
        {
            string suffix = n.ToString("D4", CultureInfo.InvariantCulture);
            var value = section.Value("Frame" + suffix, section.Value("Frame" + n));
            if (!int.TryParse(value, out int cell)) break;
            string delay = section.Value("Delay" + suffix, section.Value("Delay" + n, "0.125"));
            if (!Number(delay, out double length)) break;
            values.Add((cell, length));
        }
        return Build(values, section.Flag("Loop", true));
    }

    public static AtlasAnimation? Actor(string code)
    {
        var values = new List<(int, double)>();
        foreach (Match item in Frames.Matches(code))
        {
            // Numbered frame tables can repeat in sibling actors. Only take the first sequence.
            string index = item.Groups[1].Value;
            if (index != item.Groups[3].Value || index.Length > 0 && int.Parse(index) != values.Count ||
                !Number(item.Groups[4].Value, out double length)) break;
            values.Add((int.Parse(item.Groups[2].Value, CultureInfo.InvariantCulture), length));
            if (values.Count == 256) break;
        }
        if (values.Count == 0 && Linear.Match(code) is { Success: true } m &&
            int.TryParse(m.Groups[1].Value, out int count) && count is > 0 and <= 256 &&
            Number(m.Groups[2].Value, out double total))
            for (int i = 0; i < count; i++) values.Add((i, total / count));
        return Build(values, !Stop.IsMatch(code));
    }

    private static bool Number(string text, out double result) =>
        double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out result) &&
        double.IsFinite(result) && result is > 0 and <= 600;

    internal static AtlasAnimation? Build(List<(int Cell, double Delay)> frames, bool loop)
    {
        if (frames.Count == 0) return null;
        var cells = new int[frames.Count];
        var ends = new double[frames.Count];
        double time = 0;
        for (int i = 0; i < frames.Count; i++)
        {
            if (frames[i].Cell is < 0 or > 4095) return null;
            cells[i] = frames[i].Cell;
            ends[i] = time += frames[i].Delay;
        }
        return new(cells, ends, loop);
    }
}
