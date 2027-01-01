using System.Text.Json;
using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Import.Replays;

// beatoraja's laneShufflePattern is indexed by destination. Map it back to
// source -> destination, accounting for the different scratch positions on each deck.
internal sealed class BeatorajaLanes
{
    private readonly int[] options;
    private readonly int[]?[] patterns = new int[2][];
    public int? SourceKeys { get; }
    public ManiaModSet Mods { get; }

    public BeatorajaLanes(JsonElement root, int left, int right)
    {
        options = [left, right];
        var mods = new List<ManiaModId>();
        if (options.Contains(1)) mods.Add(ManiaModId.Mirror);
        if (options.Any(option => option is 2 or 3))
        {
            mods.Add(ManiaModId.Random);
            if (!root.TryGetProperty("laneShufflePattern", out var decks) ||
                decks.ValueKind != JsonValueKind.Array || decks.GetArrayLength() is < 1 or > 2)
                throw new InvalidDataException("issue.beatoraja.lanes");
            for (int side = 0; side < 2; side++)
            {
                if (options[side] is not (2 or 3)) continue;
                int count = decks.GetArrayLength();
                if (side >= count || decks[side].ValueKind != JsonValueKind.Array)
                    throw new InvalidDataException("issue.beatoraja.sides");
                int length = decks[side].GetArrayLength();
                int width = length switch
                {
                    6 or 8 => length - 1, 9 when count == 1 => 9,
                    _ => throw new InvalidDataException("issue.beatoraja.width")
                };
                if (SourceKeys != null && SourceKeys != count * width)
                    throw new InvalidDataException("issue.beatoraja.widths");
                SourceKeys = count * width;
                int[] permutation = new int[width];
                int seen = 0;
                for (int target = 0; target < length; target++)
                {
                    int source = decks[side][target].GetInt32() - side * length;
                    if ((uint)source >= length || (seen & 1 << source) != 0 || (source == width) != (target == width))
                        throw new InvalidDataException("issue.beatoraja.scratch");
                    seen |= 1 << source;
                    if (target < width) permutation[source] = target;
                }
                patterns[side] = permutation;
            }
        }
        Mods = mods.Count == 0 ? ManiaModSet.Empty : new(mods);
    }

    public int[]? Bind(BmsLayout layout)
    {
        if (SourceKeys != null && SourceKeys != layout.Keys)
            throw new InvalidDataException("issue.beatoraja.chart");
        if (options[0] == 0 && (!layout.Double || options[1] == 0)) return null;
        var lanes = Enumerable.Range(0, layout.Lanes).ToArray();
        for (int side = 0; side < layout.Sides; side++)
        {
            int start = layout.FirstKey + side * layout.Width;
            for (int key = 0; key < layout.Width; key++)
                lanes[start + key] = start + (patterns[side]?[key] ?? (options[side] == 1 ? layout.Width - key - 1 : key));
        }
        return lanes;
    }
}
