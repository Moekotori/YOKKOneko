using System.Globalization;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

// Read LR2's play CSV and included fragments. Keep the original image numbers
// even when a sheet is missing. Only the first matching option branch applies.
internal sealed class Lr2PlaySkin(SkinSource source, string entry)
{
    private readonly BmsSkinPlan plan = new(source, entry);
    private readonly List<string?> images = [];
    private readonly HashSet<string> stack = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<int> options = [0, 30, 34, 38];
    private int remaining = 256;
    private readonly record struct Branch(bool Parent, bool Matched);

    public static SkinDefinition Read(SkinSource source, string entry)
    {
        var reader = new Lr2PlaySkin(source, entry);
        reader.Fragment(entry);
        return reader.plan.Finish("LR2");
    }

    private static int Value(string[] row, int at, int fallback = 0) =>
        at < row.Length && int.TryParse(row[at], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) &&
        n is >= -1000000 and <= 1000000 ? n : fallback;

    private bool Match(string[] row)
    {
        for (int i = 1; i < row.Length && row[i].Length > 0; i++)
        {
            int flag = Value(row, i, 999999);
            if (options.Contains(Math.Abs(flag)) != (flag >= 0)) return false;
        }
        return true;
    }

    private void Fragment(string path)
    {
        if (stack.Count >= 16 || --remaining < 0 || !stack.Add(path))
            throw new InvalidDataException("issue.skin.index");
        var branches = new Stack<Branch>();
        bool active = true;
        using var reader = new StringReader(source.IndexedText(path, 932));
        while (reader.ReadLine() is { } line)
        {
            if (line.Length > 8192 || !line.TrimStart().StartsWith('#')) continue;
            string[] row = line.Split(',', 33, StringSplitOptions.TrimEntries);
            string command = row[0].ToUpperInvariant();
            if (command == "#IF")
            {
                if (branches.Count >= 64) throw new InvalidDataException("issue.skin.index");
                bool yes = active && Match(row);
                branches.Push(new(active, yes));
                active = yes;
                continue;
            }
            if ((command is "#ELSEIF" or "#ELSE") && branches.TryPop(out var branch))
            {
                active = branch.Parent && !branch.Matched && (command == "#ELSE" || Match(row));
                branches.Push(branch with { Matched = branch.Matched || active });
                continue;
            }
            if (command == "#ENDIF" && branches.TryPop(out var end))
            {
                active = end.Parent;
                continue;
            }
            if (!active || row.Length < 2) continue;
            switch (command)
            {
                case "#INFORMATION":
                    plan.Type = Value(row, 1, -1);
                    plan.Name = row.ElementAtOrDefault(2) ?? "";
                    plan.Author = row.ElementAtOrDefault(3) ?? "";
                    break;
                case "#RESOLUTION":
                    (plan.Width, plan.Height) = Value(row, 1) switch
                    {
                        1 => (1280, 720), 2 => (1920, 1080), 3 => (3840, 2160), _ => (640, 480)
                    };
                    break;
                case "#CUSTOMOPTION":
                    if (Value(row, 2) is > 0 and var first) options.Add(first);
                    break;
                case "#INCLUDE":
                    if (plan.Files.Resolve(path, row[1]) is { } file &&
                        Path.GetExtension(file).ToLowerInvariant() is ".csv" or ".lr2skin") Fragment(file);
                    break;
                case "#IMAGE":
                    if (images.Count > 4096) throw new InvalidDataException("issue.skin.count");
                    images.Add(plan.Files.Resolve(path, row[1]));
                    break;
                case "#DST_NOTE":
                    plan.Position(Value(row, 1, -1), new(Value(row, 3), Value(row, 4) + Value(row, 6),
                        Value(row, 5), Value(row, 6)));
                    break;
                case "#DST_BGA":
                    if (Value(row, 5) > 0 && Value(row, 6) > 0)
                        plan.Screen ??= new(Value(row, 3), Value(row, 4), Value(row, 5), Value(row, 6));
                    break;
                default:
                    if (Part(command) is { } part && row.Length >= 7)
                        plan.Add(Value(row, 1, -1), part, images.ElementAtOrDefault(Value(row, 2, -1)),
                            new(Value(row, 3), Value(row, 4), Value(row, 5), Value(row, 6)),
                            Value(row, 7, 1), Value(row, 8, 1), Value(row, 9));
                    break;
            }
        }
        stack.Remove(path);
    }

    private static BmsPart? Part(string command) => command switch
    {
        "#SRC_NOTE" => BmsPart.Tap, "#SRC_MINE" => BmsPart.Mine,
        "#SRC_LN_START" => BmsPart.Head, "#SRC_LN_END" => BmsPart.End,
        "#SRC_LN_BODY" => BmsPart.Body, "#SRC_LN_BODY_ACTIVE" => BmsPart.Active,
        "#SRC_HCN_START" => BmsPart.HellHead, "#SRC_HCN_END" => BmsPart.HellEnd,
        "#SRC_HCN_BODY" => BmsPart.HellBody, "#SRC_HCN_BODY_ACTIVE" => BmsPart.HellActive,
        _ => null
    };
}
