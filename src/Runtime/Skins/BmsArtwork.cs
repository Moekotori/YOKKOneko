using YokkoNeko.Core.Skins;

namespace YokkoNeko.Runtime.Skins;

// Sprite references borrow the same texture table as the lane notes.
public abstract record BmsArtwork(Sprite[] Beams);
public sealed record GenericArtwork(Sprite Frame, Sprite Glow, Sprite Line, Sprite[] Beams,
    Sprite Gauge, Sprite Judge) : BmsArtwork(Beams);
public sealed record AerialArtwork(Sprite[] Beams, Sprite Halo, Sprite Star, Sprite Fade) : BmsArtwork(Beams);
