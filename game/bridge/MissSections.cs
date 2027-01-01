using YokkoNeko.Core.Play;

namespace YokkoNeko.Bridge;

internal static class MissSections
{
    // One bridge crossing for the whole results view. The index is the command
    // argument. UI event coordinates never determine a new judgement time.
    public static int[] Pack(MissMap? map)
    {
        if (map == null) return [];
        var items = map.Sections();
        var packed = new int[items.Length * 3];
        for (int i = 0; i < items.Length; i++)
        {
            packed[3 * i] = items[i].FirstMs;
            packed[3 * i + 1] = items[i].LastMs;
            packed[3 * i + 2] = items[i].Count;
        }
        return packed;
    }
}
