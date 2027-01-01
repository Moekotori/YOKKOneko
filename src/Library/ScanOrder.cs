namespace YokkoNeko.Library;

// A directory notification changes only a few sets. Merge the new rows into
// the already sorted snapshot instead of sorting every path and title again.
internal static class ScanOrder
{
    public static int CompareFile(LibraryFile a, LibraryFile b)
    {
        int order = string.CompareOrdinal(a.Path, b.Path);
        if (order == 0) order = string.CompareOrdinal(a.Container, b.Container);
        return order != 0 ? order : string.CompareOrdinal(a.Entry, b.Entry);
    }

    public static List<T> Merge<T>(IReadOnlyList<T>? previous, List<T> updates, Comparison<T> compare,
        CancellationToken token, HashSet<T>? replaced = null)
    {
        updates.Sort(compare);
        if (previous == null || previous.Count == 0) return updates;
        var result = new List<T>(previous.Count + updates.Count - (replaced?.Count ?? 0));
        int next = 0;
        foreach (var item in previous)
        {
            token.ThrowIfCancellationRequested();
            if (replaced?.Contains(item) == true) continue;
            while (next < updates.Count && compare(updates[next], item) < 0) result.Add(updates[next++]);
            result.Add(item);
        }
        while (next < updates.Count) result.Add(updates[next++]);
        return result;
    }
}
