using System.Globalization;
using YokkoNeko.Core;

namespace YokkoNeko.Runtime.Downloads;

// Bounds use the displayed precision. A whole star band (stars=4) contains 4.00 through 4.99.
public sealed record ChartQuery(ChartFormat Format, string Text, int Keys = 0, double? Minimum = null,
    double? Maximum = null, string Problem = "")
{
    public bool Filtered => Keys != 0 || Minimum.HasValue || Maximum.HasValue;

    public static double BandEnd(ChartFormat format, int number) =>
        format == ChartFormat.Bms ? number : Math.Round(number + .99, 2);

    public bool Matches(int keys, double rating) =>
        (Keys == 0 || keys == Keys) && (Minimum == null && Maximum == null ||
            rating > 0 && !(rating < Minimum || rating > Maximum));

    public static ChartQuery Parse(ChartFormat format, string text)
    {
        bool bms = format == ChartFormat.Bms;
        var words = new List<string>();
        int keys = 0;
        double? min = null, max = null;
        string problem = "";
        foreach (string word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            string term = word.Length == 2 && word[1] is 'K' or 'k' && char.IsAsciiDigit(word[0])
                ? "key=" + word[0] : word;
            int start = term.AsSpan().IndexOfAny("<>=!");
            string field = start > 0 ? term[..start].ToLowerInvariant() : "";
            if (field is not ("key" or "keys" or "cs" or "star" or "stars" or "sr" or "lv" or "level"))
            {
                words.Add(word);
                continue;
            }
            int end = start + 1;
            if (end < term.Length && term[end] == '=') end++;
            string op = term[start..end];
            string value = term[end..];
            if (field is "key" or "keys" or "cs")
            {
                if (op is not ("=" or "==") || value.Length != 1 ||
                    value[0] != '7' && value[0] != (bms ? '5' : '4') ||
                    keys != 0 && keys != value[0] - '0')
                    problem = bms ? "bms_keys" : "osu_keys";
                else keys = value[0] - '0';
                continue;
            }

            if (bms != (field is "lv" or "level"))
            {
                problem = bms ? "bms_level" : "osu_stars";
                continue;
            }
            var parts = value.Split(["..", "-"], StringSplitOptions.None);
            if (parts.Length > 2 || !Number(parts[0], bms, out double n))
            {
                problem = "range";
                continue;
            }
            if (parts.Length == 2)
            {
                if (op is not ("=" or "==") || !Number(parts[1], bms, out double upper)) problem = "range";
                else { Lower(n); Upper(upper); }
                continue;
            }
            double step = bms ? 1 : .01;
            switch (op)
            {
                case "=":
                case "==":
                    Lower(n);
                    Upper(value.Contains('.') ? n : BandEnd(format, (int)n));
                    break;
                case ">": Lower(Math.Round(n + step, 2)); break;
                case ">=": Lower(n); break;
                case "<": Upper(Math.Round(n - step, 2)); break;
                case "<=": Upper(n); break;
                default: problem = "range"; break;
            }
        }
        if (min > max || max <= 0) problem = "range";
        return new(format, string.Join(' ', words), keys, min, max, problem);

        void Lower(double n) => min = Math.Max(min ?? n, n);
        void Upper(double n) => max = Math.Min(max ?? n, n);
    }

    private static bool Number(string text, bool integer, out double value) =>
        double.TryParse(text, integer ? NumberStyles.None : NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out value) && value is >= 0 and <= 999 && Math.Round(value, 2) == value;

    public string Compose()
    {
        var terms = new List<string>();
        if (Text.Length != 0) terms.Add(Text);
        if (Keys > 0) terms.Add($"key={Keys}");
        bool bms = Format == ChartFormat.Bms;
        string field = bms ? "level" : "stars";
        string Num(double n) => n.ToString("0.##", CultureInfo.InvariantCulture);
        if (Minimum is double low && Maximum is double high)
        {
            if (low == Math.Floor(low) && high == BandEnd(Format, (int)low))
                terms.Add($"{field}={Num(low)}");
            else terms.Add($"{field}={Num(low)}-{Num(high)}");
        }
        else if (Minimum is double from) terms.Add($"{field}>={Num(from)}");
        else if (Maximum is double to) terms.Add($"{field}<={Num(to)}");
        return string.Join(' ', terms);
    }
}
