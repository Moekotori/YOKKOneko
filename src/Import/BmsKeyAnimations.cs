using System.Globalization;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Import;

// A compact pattern is compiled only once even if hundreds of A5 events use it.
internal sealed class BmsKeyAnimations(BmsDocument doc, BmsLayout layout, bool pms,
    Func<int, byte, int, BgaCue> picture)
{
    private readonly Dictionary<int, BgaBinding?> definitions = [];
    public List<BgaBinding> Bindings { get; } = [];
    private int budget = 250_000;

    public void Bind(double at, int id)
    {
        if (at is not (>= 0 and <= 86_400_000)) return;
        if (!definitions.TryGetValue(id, out var binding))
            definitions[id] = binding = Parse(doc.Lookup("SWBGA", id));
        if (binding.HasValue) Bindings.Add(binding.Value with { At = at });
    }

    private BgaBinding? Parse(ReadOnlySpan<char> text)
    {
        int end = text.IndexOfAny(' ', '\t', '\u3000');
        if (end < 1) return null;
        Span<Range> parts = stackalloc Range[6];
        var options = text[..end];
        if (options.Split(parts, ':') != 5) return null;
        static int Value(ReadOnlySpan<char> field) => int.TryParse(field, NumberStyles.None,
            CultureInfo.InvariantCulture, out int n) ? n : -1;
        int frame = Value(options[parts[0]]), time = Value(options[parts[1]]);
        int lane = Lane(Value(options[parts[2]])), loop = Value(options[parts[3]]);
        if (frame < 1 || time < 0 || lane < 0 || loop is not (0 or 1) ||
            !BmsBga.Colour(options[parts[4]], out byte alpha, out int key)) return null;
        var pattern = text[end..].TrimStart();
        int comment = pattern.IndexOfAny(" \t;\u3000");
        if (comment >= 0) pattern = pattern[..comment];
        if (pattern.IsEmpty || (pattern.Length & 1) != 0 || pattern.Length / 2 > budget) return null;
        budget -= pattern.Length / 2;
        var frames = new BgaCue[pattern.Length / 2];
        for (int i = 0; i < frames.Length; i++) frames[i] = picture(doc.Pack(pattern.Slice(i * 2, 2)), alpha, key);
        return new(0, lane, new(frame, time, loop == 1, frames));
    }

    private int Lane(int channel)
    {
        if (pms) return channel is >= 11 and <= 19 or >= 22 and <= 25 ? PmsChannels.Lane(channel) : -1;
        if (channel < 11 || channel > (layout.Double ? 29 : 19)) return -1;
        int column = channel % 10;
        if (column == 6) return layout.Manual ? layout.Lane(channel) : -1;
        if (column is 0 or 7 || (column >= 8 ? column - 2 : column) > layout.Width) return -1;
        return layout.Lane(channel);
    }
}
