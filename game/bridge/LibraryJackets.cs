using System;
using System.Collections.Generic;
using Godot;
using YokkoNeko.Library;

namespace YokkoNeko.Bridge;

// One decode at a time. The overview (-1) borrows real source IDs for cancellable requests.
internal sealed class LibraryJackets
{
    private readonly SongCovers covers = new();
    private readonly Dictionary<int, IndexedChart[]> samples = [];
    private readonly Queue<int> candidates = new();
    private int selected = -1, attempt;
    private bool shown;
    public event Action<int, Variant>? Loaded;

    public LibraryJackets()
    {
        covers.Loaded += (_, _, art) => Show(art);
        covers.Missing += (_, _) => Next();
    }

    private void Show(Variant art)
    {
        shown = true;
        candidates.Clear();
        Loaded?.Invoke(selected, art);
    }

    public void Add(int index, IndexedChart[] songs)
    {
        samples[index] = songs;
        if (selected == index) Select(index);
        else if (selected < 0 && !shown && songs.Length > 0 && !candidates.Contains(index))
        {
            candidates.Enqueue(index);
            if (candidates.Count == 1) Next();
        }
    }

    public void Select(int index)
    {
        covers.Retain([], -1);
        candidates.Clear();
        shown = false;
        selected = index;
        attempt = 0;
        if (index >= 0 && samples.ContainsKey(index)) candidates.Enqueue(index);
        Next();
    }

    private void Next()
    {
        while (candidates.TryPeek(out int index))
        {
            var songs = samples[index];
            if (attempt >= songs.Length)
            {
                candidates.Dequeue();
                attempt = 0;
                continue;
            }
            if (covers.Get(index, true, songs[attempt++]) is not { } cached) return;
            using var art = Variant.From(cached);
            Show(art);
            return;
        }
        if (selected >= 0) Loaded?.Invoke(selected, default);
    }

    public void Clear()
    {
        selected = -1;
        candidates.Clear();
        samples.Clear();
        covers.Clear();
    }
}
