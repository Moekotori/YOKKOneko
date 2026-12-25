using System.Numerics;

namespace YokkoNeko.Core.Storyboards;

public enum StoryLayer : byte { Background, Fail, Pass, Foreground, Overlay }
public enum StoryEvent : byte { Hit, HitSound, Passing, Failing }
public readonly record struct StoryVideo(string Path, double StartMs);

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
    internal StoryLoop[] Loops { get; }
    internal StoryTrigger[] Triggers { get; }
    internal bool TriggerOnly => Commands == null && Loops.Length == 0;

    public StorySprite(StoryLayer layer, Vector2 origin, Vector2 position, int[] frames, double frameDelay,
        bool loopOnce, StorySequence? commands, StoryLoop[] loops, StoryTrigger[] triggers)
    {
        Layer = layer;
        Origin = origin;
        Position = position;
        Frames = frames;
        FrameDelay = frameDelay;
        LoopOnce = loopOnce;
        Commands = commands;
        Loops = loops;
        Triggers = triggers;
        Start = commands?.Start ?? double.PositiveInfinity;
        End = commands?.End ?? double.NegativeInfinity;
        foreach (var loop in loops)
        {
            double first = loop.Offset + loop.Sequence.Start;
            Start = Math.Min(Start, first);
            End = Math.Max(End, first + loop.Sequence.Duration * loop.Iterations);
        }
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
    public bool FitToStage { get; init; }
    public bool UseSkinSprites { get; init; }
    public StoryVideo? Video { get; init; }
    public string[] Images { get; }
    public StorySprite[] Sprites { get; }
    public int BackgroundImage { get; }
    public int SkippedLines { get; }
    public double End { get; }
    public int TriggerCount => Triggers.Length;
    internal int GroupCount { get; }
    internal StoryIndex Lifetimes { get; }
    internal StoryIndex Windows { get; }
    internal (int Sprite, StoryTrigger Command, int Group)[] Triggers { get; }

    public Storyboard(bool widescreen, string[] images, IEnumerable<StorySprite> sprites, int backgroundImage, int skipped)
    {
        Widescreen = widescreen;
        Images = images;
        BackgroundImage = backgroundImage;
        SkippedLines = skipped;
        // Stable sort preserves declaration order across local and shared streams.
        Sprites = sprites.OrderBy(s => s.Layer).ToArray();
        var triggers = new List<(int, StoryTrigger, int)>();
        var groups = new Dictionary<int, int>();
        for (int i = 0; i < Sprites.Length; i++)
        {
            var sprite = Sprites[i];
            if (!sprite.TriggerOnly) End = Math.Max(End, sprite.End);
            groups.Clear();
            foreach (var trigger in sprite.Triggers)
            {
                int group = -1;
                if (sprite.TriggerOnly && trigger.Group != 0 && !groups.TryGetValue(trigger.Group, out group))
                    groups.Add(trigger.Group, group = GroupCount++);
                triggers.Add((i, trigger, group));
            }
        }
        Triggers = triggers.ToArray();
        Lifetimes = new(Sprites.Length, i => (Sprites[i].Start, Sprites[i].End));
        Windows = new(Triggers.Length, i => (Triggers[i].Command.Start, Triggers[i].Command.End));
    }

    public static bool LayerEnabled(StoryLayer layer, bool passing) =>
        layer != (passing ? StoryLayer.Fail : StoryLayer.Pass);
}

// A median interval tree serves both sprite lifetimes and trigger windows.
// Bounds are inclusive for triggers. The view uses an exclusive lifetime end.
internal sealed class StoryIndex
{
    private struct Item(int id, double start, double end)
    {
        public readonly int Id = id;
        public readonly double Start = start, End = end;
        public double Maximum = end;
    }

    private readonly Item[] items;

    public StoryIndex(int count, Func<int, (double Start, double End)> bounds)
    {
        items = new Item[count];
        for (int i = 0; i < count; i++)
        {
            var (start, end) = bounds(i);
            items[i] = new(i, start, end);
        }
        Array.Sort(items, static (a, b) => a.Start.CompareTo(b.Start));
        if (count > 0) Build(0, count);
    }

    private double Build(int lo, int hi)
    {
        int mid = (lo + hi) >> 1;
        ref double max = ref items[mid].Maximum;
        if (lo < mid) max = Math.Max(max, Build(lo, mid));
        if (mid + 1 < hi) max = Math.Max(max, Build(mid + 1, hi));
        return max;
    }

    public int Find(double at, Span<int> result) => items.Length == 0 ? 0 : Visit(0, items.Length, at, result);

    private int Visit(int lo, int hi, double at, Span<int> result)
    {
        int mid = (lo + hi) >> 1;
        ref readonly var node = ref items[mid];
        if (result.IsEmpty || items[lo].Start > at || at > node.Maximum) return 0;
        int n = 0;
        if (at >= node.Start && at <= node.End) result[n++] = node.Id;
        if (lo < mid) n += Visit(lo, mid, at, result[n..]);
        if (mid + 1 < hi) n += Visit(mid + 1, hi, at, result[n..]);
        return n;
    }
}
