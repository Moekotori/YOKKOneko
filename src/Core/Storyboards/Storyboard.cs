using System.Numerics;

namespace YokkoNeko.Core.Storyboards;

public enum StoryLayer : byte { Background, Fail, Pass, Foreground, Overlay, Video }
public enum StoryEvent : byte { Hit, HitSound, Passing, Failing, Miss, KeyState }
public readonly record struct StoryVideo(string Path, double StartMs, double EndMs = double.PositiveInfinity,
    BgaPlane Plane = BgaPlane.Base)
{
    public bool Foreground => Plane is BgaPlane.Layer or BgaPlane.Layer2 or BgaPlane.Poor;
    public BgaPlayback Playback { get; init; }
    public Vector2 Offset { get; init; }
    public StorySequence? Commands { get; init; }
    public StoryTrigger[] Triggers { get; init; } = [];
    public bool AbsoluteSize => Commands?.HasScale == true;
    internal int Target { get; init; }
}

public readonly record struct StoryLoop(double Offset, int Iterations, StorySequence Sequence);
public readonly record struct StoryTrigger(double Start, double End, StoryEvent Event, byte Normal,
    byte Addition, byte Effect, int SampleIndex, int Group, StorySequence Sequence);

public sealed class StorySprite
{
    public StoryLayer Layer { get; }
    public Vector2 Origin { get; }
    public Vector2 Position { get; }
    public int[] Frames { get; }
    public double FrameDelay { get; }
    public bool LoopOnce { get; }
    public double Start { get; }
    public double End { get; }
    internal StorySequence? Commands { get; }
    internal StoryTrigger[] Triggers { get; }
    internal bool TriggerOnly => Commands == null;

    public StorySprite(StoryLayer layer, Vector2 origin, Vector2 position, int[] frames, double frameDelay,
        bool loopOnce, StorySequence? commands, StoryTrigger[] triggers)
    {
        Layer = layer;
        Origin = origin;
        Position = position;
        Frames = frames;
        FrameDelay = frameDelay;
        LoopOnce = loopOnce;
        Commands = commands;
        Triggers = triggers;
        Start = commands is { } sequence && triggers.Length == 0 ? Math.Min(sequence.VisibleStart, sequence.End) :
            commands?.Start ?? double.PositiveInfinity;
        End = commands?.End ?? double.NegativeInfinity;
        if (TriggerOnly)
            foreach (var trigger in triggers)
            {
                Start = Math.Min(Start, trigger.Start);
                End = Math.Max(End, trigger.End + Math.Max(0, trigger.Sequence.End));
            }
    }

    internal int FrameAt(double elapsed)
    {
        if (Frames.Length == 1) return Frames[0];
        double frame = Math.Floor(Math.Max(0, elapsed) / FrameDelay);
        int index = LoopOnce ? (int)Math.Min(frame, Frames.Length - 1) : (int)(frame % Frames.Length);
        return Frames[index];
    }
}

public sealed class Storyboard
{
    public bool Widescreen { get; }
    public BgaTimeline? Bga { get; private set; }
    internal Storyboard RemapBgaKeys(int[] lanes)
    {
        if (Bga?.Keys == null) return this;
        var copy = (Storyboard)MemberwiseClone();
        copy.Bga = Bga.Remap(lanes);
        return copy;
    }
    public bool FitToStage => Bga != null;
    public bool UseSkinSprites { get; init; }
    public StoryVideo[] Videos { get; }
    public Vector2 BackgroundOffset { get; init; }
    public StoryVideo? Video => Videos.Length == 0 ? null : Videos[0];
    public string[] Images { get; }
    public StorySprite[] Sprites { get; }
    public int BackgroundImage { get; }
    public int SkippedLines { get; }
    public double Start { get; } = double.PositiveInfinity;
    public double End { get; }
    public double OutroEnd { get; }
    public int TriggerCount => Triggers.Length;
    internal int GroupCount { get; }
    internal StoryIndex Lifetimes { get; }
    internal StoryIndex Windows { get; }
    internal (int Target, StoryTrigger Command, int Group)[] Triggers { get; }

    public Storyboard(bool widescreen, string[] images, IEnumerable<StorySprite> sprites, int backgroundImage, int skipped,
        StoryVideo[]? videos = null, BgaTimeline? bga = null)
    {
        Bga = bga;
        if (bga != null) OutroEnd = bga.LastChange + 850;
        Widescreen = widescreen;
        Images = images;
        BackgroundImage = backgroundImage;
        SkippedLines = skipped;
        // Stable sort preserves declaration order across local and shared streams.
        Sprites = sprites.OrderBy(s => s.Layer == StoryLayer.Video ? -1 : (int)s.Layer).ToArray();
        Videos = videos ?? [];
        var triggers = new List<(int, StoryTrigger, int)>();
        var groups = new Dictionary<int, int>();
        for (int i = 0; i < Sprites.Length + Videos.Length; i++)
        {
            StoryTrigger[] commands;
            if (i < Sprites.Length)
            {
                var sprite = Sprites[i];
                if (sprite.Commands is { } sequence)
                {
                    // An invisible setup key (often at a sentinel timestamp)
                    // must not add a minute of silence before a trigger effect.
                    Start = Math.Min(Start, sequence.VisibleStart);
                    End = Math.Max(End, sprite.End);
                    // Legacy playback waits for the first pass, even if a
                    // decorative loop continues for thousands of iterations.
                    if (double.IsFinite(sequence.VisibleStart))
                        OutroEnd = Math.Max(OutroEnd, sequence.FirstPassEnd);
                }
                commands = sprite.Triggers;
            }
            else
            {
                ref var clip = ref Videos[i - Sprites.Length];
                clip = clip with { Target = i };
                commands = clip.Triggers;
            }
            if (commands.Length == 0) continue;
            groups.Clear();
            foreach (var trigger in commands)
            {
                int group = -1;
                if (trigger.Group != 0 && !groups.TryGetValue(trigger.Group, out group))
                    groups.Add(trigger.Group, group = GroupCount++);
                triggers.Add((i, trigger, group));
            }
        }
        Triggers = triggers.ToArray();
        Lifetimes = new(Sprites.Length, i => (Sprites[i].Start, Sprites[i].End), i => !Sprites[i].TriggerOnly);
        Windows = new(Triggers.Length, i => (Triggers[i].Command.Start, Triggers[i].Command.End));
    }

    public static bool LayerEnabled(StoryLayer layer, bool passing) =>
        layer != (passing ? StoryLayer.Fail : StoryLayer.Pass);
}
