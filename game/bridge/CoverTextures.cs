using System.Collections.Generic;
using Godot;

namespace YokkoNeko.Bridge;

// Main thread only. Each cache owns the managed reference to its uploads.
// Godot controls and crossfades keep their own native references until hidden.
internal sealed class CoverTextures<TKey>(int capacity) where TKey : notnull
{
    private readonly Dictionary<TKey, LinkedListNode<(TKey Key, Texture2D Art)>> cache = new(capacity);
    private readonly LinkedList<(TKey Key, Texture2D Art)> order = new();

    public Texture2D? Get(TKey key, bool touch = true)
    {
        if (!cache.TryGetValue(key, out var node)) return null;
        if (touch && node != order.Last)
        {
            order.Remove(node);
            order.AddLast(node);
        }
        return node.Value.Art;
    }

    public Texture2D Upload(TKey key, Image image)
    {
        // Another request for the same media may have completed during decode.
        if (Get(key) is { } existing) return existing;
        var art = ImageTexture.CreateFromImage(image);
        if (order.Count == capacity)
        {
            var oldest = order.First!.Value;
            order.RemoveFirst();
            cache.Remove(oldest.Key);
            oldest.Art.Dispose();
        }
        cache.Add(key, order.AddLast((key, art)));
        return art;
    }

    public void Clear()
    {
        foreach (var item in order) item.Art.Dispose();
        order.Clear();
        cache.Clear();
    }
}
