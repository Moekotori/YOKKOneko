using System.Globalization;
using System.Numerics;
using YokkoNeko.Core.Storyboards;
using static YokkoNeko.Import.OsuReader;

namespace YokkoNeko.Import;

// Parse directly from spans. A single large storyboard can have hundreds of
// thousands of transform lines, most of which need no temporary strings.
internal static class OsuStoryCommands
{
    public static bool Number(ReadOnlySpan<char> field, out double n) =>
        double.TryParse(field, NumberStyles.Float, CultureInfo.InvariantCulture, out n) &&
        n is >= -86_400_000 and <= 86_400_000;

    private static bool Component(ref ReadOnlySpan<char> line, out float value) =>
        float.TryParse(Next(ref line), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
        && value is >= -10_000_000 and <= 10_000_000;

    private static bool Value(ref ReadOnlySpan<char> line, int width, out Vector3 value)
    {
        value = default;
        return Component(ref line, out value.X) && (width < 2 || Component(ref line, out value.Y))
            && (width < 3 || Component(ref line, out value.Z));
    }

    public static bool Parse(ReadOnlySpan<char> type, ReadOnlySpan<char> line, double offset,
        List<StoryCommand> output, int budget)
    {
        if (!byte.TryParse(Next(ref line), out byte easing) ||
            !Number(Next(ref line), out double start)) return false;
        var until = Next(ref line);
        double end = start;
        if (!until.IsEmpty && !Number(until, out end)) return false;
        if (end < start) return false;
        double duration = end - start;
        start += offset;
        end += offset;
        if (type is "P")
        {
            var flag = Next(ref line);
            if (flag is not ("A" or "H" or "V")) return false;
            var property = flag is "A" ? StoryProperty.Additive : flag is "H" ? StoryProperty.FlipX : StoryProperty.FlipY;
            output.Add(new(property, easing, start, end, Vector3.One, Vector3.One));
            return true;
        }

        var target = type switch
        {
            "F" => StoryProperty.Alpha, "M" or "MX" => StoryProperty.X, "MY" => StoryProperty.Y,
            "V" => StoryProperty.VectorScale, "S" => StoryProperty.Scale,
            "C" => StoryProperty.Colour, "R" => StoryProperty.Rotation, _ => (StoryProperty)255
        };
        if (target == (StoryProperty)255) return false;
        int width = type is "C" ? 3 : type is "M" or "V" ? 2 : 1;
        if (!Value(ref line, width, out var from)) return false;
        int initial = output.Count;
        do
        {
            var to = from;
            if (!line.IsEmpty)
            {
                // Legacy M/V/C can omit trailing destination components.
                if (!Component(ref line, out to.X) ||
                    width >= 2 && !line.IsEmpty && !Component(ref line, out to.Y) ||
                    width >= 3 && !line.IsEmpty && !Component(ref line, out to.Z)) return false;
            }
            if (output.Count - initial + (type is "M" ? 2 : 1) > budget || end > 86_400_024) return false;
            output.Add(new(target, easing, start, end, width == 3 ? from / 255 : from, width == 3 ? to / 255 : to));
            if (type is "M") output.Add(new(StoryProperty.Y, easing, start, end, new(from.Y), new(to.Y)));
            // osu! shorthand chains reuse the previous end and the original duration.
            from = to;
            start = end;
            end += duration;
        } while (!line.IsEmpty);
        return true;
    }

    public static bool Trigger(ReadOnlySpan<char> line, int offset, out StoryTrigger trigger)
    {
        trigger = default;
        var name = Next(ref line);
        var from = Next(ref line);
        var to = Next(ref line);
        double start = -86_400_000, end = 86_400_000;
        if (!from.IsEmpty && !Number(from, out start) || !to.IsEmpty && !Number(to, out end) || end < start)
            return false;
        int.TryParse(Next(ref line), out int group);
        byte normal = 0, addition = 0, effect = 0;
        // An omitted suffix matches every sample index. Explicit 0 matches
        // only the default set after timing-point inheritance.
        int index = -1;
        StoryEvent kind;
        if (name is "Passing") kind = StoryEvent.Passing;
        else if (name is "Failing") kind = StoryEvent.Failing;
        else if (name is "HitObjectHit") kind = StoryEvent.Hit;
        else if (Consume(ref name, "HitSound"))
        {
            kind = StoryEvent.HitSound;
            normal = Bank(ref name);
            int before = name.Length;
            addition = Bank(ref name);
            bool twoBanks = before != name.Length;
            if (Consume(ref name, "Whistle")) effect = 2;
            else if (Consume(ref name, "Finish")) effect = 4;
            else if (Consume(ref name, "Clap")) effect = 8;
            if (!twoBanks && effect != 0) (normal, addition) = (0, normal);
            if (!name.IsEmpty && (!int.TryParse(name, out index) || index < 0)) return false;
        }
        else return false;
        trigger = new(start + offset, end + offset, kind, normal, addition, effect, index, group, null!);
        return true;
    }

    private static byte Bank(ref ReadOnlySpan<char> name)
    {
        if (Consume(ref name, "Normal")) return 1;
        if (Consume(ref name, "Soft")) return 2;
        if (Consume(ref name, "Drum")) return 3;
        Consume(ref name, "All");
        return 0;
    }

    private static bool Consume(ref ReadOnlySpan<char> name, string prefix)
    {
        if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
        name = name[prefix.Length..];
        return true;
    }
}
