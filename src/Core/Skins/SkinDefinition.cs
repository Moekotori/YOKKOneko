using System.Text.Json.Serialization;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Skins;

public sealed record SkinDefinition(string Name, string Author, string Format, SkinMode[] Modes)
{
    // A converted import can keep its original attribution while using another layout format.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SourceFormat { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BmsSkinDesign? Deck { get; init; }
    // Optional for packages installed before support for osu! UseSkinSprites.
    public string[]? ImageNames { get; init; }
}

public sealed record SkinMode(
    SkinLane[] Lanes, float HitPosition = 402, bool UpsideDown = false, bool KeysUnderNotes = true,
    float HeightScale = 0, float[]? Lines = null, uint LineColor = 0xffffff40,
    Sprite? Hint = null, Sprite? Left = null, Sprite? Right = null, Sprite? Bottom = null,
    bool JudgementLine = true, uint JudgementColor = 0xffffffff, bool Centered = false,
    float BodyStart = 0, float BodyStop = 0, Sprite?[]? Ratings = null, float ScorePosition = 160,
    Sprite? StageLight = null, float LightPosition = 413, float? ColumnStart = null, float ColumnRight = 0,
    SkinHud? Hud = null, LaneCover[]? Covers = null, Sprite? Top = null,
    float BarHeight = 0, uint BarColor = 0xffffff80, bool LayeredSounds = true, bool InterfaceOnly = false)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReceptorStage? Stage { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SkinModel[]? Models { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ScriptedActors? Scripts { get; init; }
    // One opaque fill across all columns and gaps. Key feedback stays on the receptors.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SolidLanes { get; init; }
    public int Keys => Lanes.Length;
    public static SkinMode Default(int keys) => new(Enumerable.Range(0, keys)
        .Select(_ => new SkinLane(46, 2, 0x000000ff)).ToArray()) { SolidLanes = true };
}

// Dimensions use the same 480-high coordinate space as the rest of the skin.
// With bottom-anchored receptors, the hit edge depends on the key texture's aspect.
public sealed record ReceptorStage(float Padding, float OffsetX, float ReceptorInset, float HitOffset,
    float LightOffset, float LightScale, bool HideTail, Sprite? Mask, Sprite? TimingLine,
    Sprite? TopCover, Sprite? BottomCover, float EffectX, float EffectY, float FlashScale, float GlowScale);

public sealed record SpecialNotes(Sprite? Mine, Sprite? Lift = null, Sprite? RollHead = null,
    Sprite? RollBody = null, Sprite? RollTail = null, Sprite? ActiveRollHead = null,
    Sprite? ActiveRollBody = null, Sprite? ActiveRollTail = null, Sprite? RollGlow = null);

public sealed record SkinLane(float Width, float Gap, uint Color,
    Sprite? Tap = null, Sprite? Head = null, Sprite? Body = null, Sprite? Tail = null,
    Sprite? Key = null, Sprite? Pressed = null, int BodyStyle = 0,
    Sprite? ActiveBody = null, Sprite? ActiveHead = null, Sprite? ActiveTail = null,
    Sprite? Flash = null, Sprite? Glow = null, uint LightColor = 0xffffff25,
    float FlashWidth = 0, float GlowWidth = 0)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SpecialNotes? Special { get; init; }
    public IEnumerable<Sprite?> Sprites() =>
        [Tap, Head, Body, Tail, Key, Pressed, ActiveBody, ActiveHead, ActiveTail, Flash, Glow,
         Special?.Mine, Special?.Lift, Special?.RollHead, Special?.RollBody, Special?.RollTail,
         Special?.ActiveRollHead, Special?.ActiveRollBody, Special?.ActiveRollTail, Special?.RollGlow];
}

public static class SkinGeometry
{
    public static (float Left, float Width) Stage(float viewport, float scale, float width,
        float? start, float right)
    {
        float span = Math.Min(viewport, width * scale);
        if (!start.HasValue) return ((viewport - span) / 2, span);
        // Preserve the playable width before moving a stage that falls outside a narrow screen.
        float margin = Math.Clamp(right * scale, 0, Math.Max(0, viewport - span));
        return (Math.Clamp(start.Value * scale, 0, Math.Max(0, viewport - margin - span)), span);
    }

    // Move the visual tail only. A short hold can collapse to its head, never reverse.
    public static float CutTail(float head, float tail, float width, float cut) =>
        tail + Math.Clamp(head - tail, -width * cut, width * cut);

    // Work in receptor-relative distances so the same span works for both skin directions.
    // A tail cut shortens an endpoint, never a turnaround in the middle of a hold.
    public static (float Min, float Max, float Tail) Hold(in NotePlacement path, float width, float cut,
        float headOffset = 0, float tailOffset = 0, float bodyStart = 0, float bodyStop = 0)
    {
        float head = path.Head + headOffset;
        float tail = CutTail(head, path.Tail + tailOffset, width, cut);
        bool backwards = path.Tail < path.Head;
        float signedWidth = backwards ? -width : width;
        float from = head + bodyStart * signedWidth, to = tail + bodyStop * signedWidth;
        float min = backwards ? to : from, max = backwards ? from : to;
        if (path.Min < Math.Min(path.Head, path.Tail)) min = Math.Min(min, path.Min + headOffset);
        if (path.Max > Math.Max(path.Head, path.Tail)) max = Math.Max(max, path.Max + headOffset);
        return (min, max, tail);
    }
}
