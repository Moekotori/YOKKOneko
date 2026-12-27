using YokkoNeko.Core.Skins;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Skins;

// Sprite references borrow the same texture table as the lane notes.
public abstract record BmsArtwork(Sprite[] Beams);
public sealed record GenericArtwork(Sprite Frame, Sprite Glow, Sprite Line, Sprite[] Beams,
    Sprite Gauge, Sprite Judge) : BmsArtwork(Beams);
public sealed record AerialArtwork(Sprite[] Beams, Sprite Halo, Sprite Star, Sprite Fade) : BmsArtwork(Beams);
public sealed record OrbitArtwork(BmsLayout Layout, Sprite[] Beams, Sprite[] Keycaps, Sprite Disc,
    Sprite Flare, BmsMonitor? Screen = null) : BmsArtwork(Beams);
public readonly record struct BmsMonitor(float X, float Y, float Width, float Height);
