using System;
using System.Collections.Generic;
using Godot;
using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Gameplay;

// The canvas owns the first frame. Only extra GIF textures belong to this table.
internal sealed class BgaTextures : IDisposable
{
    private readonly ImageTexture?[] first;
    private readonly Dictionary<int, (BgaFrameTimes Timing, ImageTexture[] Extra)> animations = new();

    public BgaTextures(ImageTexture?[] first, StoryboardImages source)
    {
        this.first = first;
        foreach (var (index, clip) in source.Animated)
            animations.Add(index, (clip.Timing, Array.ConvertAll(clip.Extra, ImageTexture.CreateFromImage)));
    }

    public ImageTexture? At(in BgaCue cue, double ms, double miss)
    {
        if (animations.TryGetValue(cue.Image, out var clip))
        {
            int frame = clip.Timing.FrameAt(ms - (cue.Plane == BgaPlane.Poor ? miss : cue.OriginMs));
            if (frame > 0) return clip.Extra[frame - 1];
        }
        return first[cue.Image];
    }

    public void Dispose()
    {
        foreach (var clip in animations.Values)
            foreach (var texture in clip.Extra) texture?.Dispose();
        animations.Clear();
    }
}
