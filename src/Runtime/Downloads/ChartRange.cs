using System.Globalization;

namespace YokkoNeko.Runtime.Downloads;

// Bounds are inclusive. A strict comparison advances one unit of the displayed precision.
public readonly record struct ChartRange(double? Min = null, double? Max = null)
{
    public bool Active => Min != null || Max != null;
    public bool Matches(double value, bool allowZero = false) =>
        !Active || (value > 0 || allowZero && value == 0) && !(value < Min || value > Max);

    public bool TryIntersect(string op, string value, bool integer, int limit, out ChartRange result,
        bool starBand = false, bool allowZero = false)
    {
        result = this;
        bool Read(string text, out double n) =>
            double.TryParse(text, integer ? NumberStyles.None : NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out n) && n >= 0 && n <= limit && Math.Round(n, 2) == n;
        var parts = value.Split(["..", "-"], StringSplitOptions.None);
        if (parts.Length > 2 || !Read(parts[0], out var number)) return false;

        double? low = Min, high = Max;
        void Lower(double n) => low = Math.Max(low ?? n, n);
        void Upper(double n) => high = Math.Min(high ?? n, n);
        double step = integer ? 1 : .01;
        if (parts.Length == 2)
        {
            if (op is not ("=" or "==") || !Read(parts[1], out var end)) return false;
            Lower(number);
            Upper(end);
        }
        else
        {
            switch (op)
            {
                case "=":
                case "==":
                    Lower(number);
                    Upper(starBand && !value.Contains('.') ? StarEnd((int)number) : number);
                    break;
                case ">": Lower(Math.Round(number + step, 2)); break;
                case ">=": Lower(number); break;
                case "<": Upper(Math.Round(number - step, 2)); break;
                case "<=": Upper(number); break;
                default: return false;
            }
        }
        if (low > high || high < 0 || !allowZero && high == 0 || low > limit) return false;
        result = new(low, high);
        return true;
    }

    private static double StarEnd(int number) => Math.Round(number + .99, 2);

    public void Append(List<string> terms, string field, bool starBand = false)
    {
        static string Num(double n) => n.ToString("0.##", CultureInfo.InvariantCulture);
        if (Min is double low && Max is double high)
        {
            if (starBand ? low == Math.Floor(low) && high == StarEnd((int)low) : low == high)
                terms.Add($"{field}={Num(low)}");
            else terms.Add($"{field}={Num(low)}-{Num(high)}");
        }
        else if (Min is double from) terms.Add($"{field}>={Num(from)}");
        else if (Max is double to) terms.Add($"{field}<={Num(to)}");
    }
}
