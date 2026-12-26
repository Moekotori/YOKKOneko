using System.Numerics;

namespace YokkoNeko.Core.Storyboards;

public enum StoryProperty : byte { X, Y, Scale, VectorScale, Rotation, Colour, Alpha, Additive, FlipX, FlipY }

public readonly record struct StoryCommand(StoryProperty Property, byte Easing, double Start, double End,
    Vector3 From, Vector3 To)
{
    // Used as a stable tie-breaker during compilation. The first key of each
    // compiled property stores the exclusive end of its range instead.
    internal int Index { get; init; }

    internal Vector3 Value(double time)
    {
        if (Property >= StoryProperty.Additive)
            return Start == End || time >= Start && time < End ? Vector3.One : Vector3.Zero;
        if (time < Start) return From;
        if (time >= End || From == To) return To;
        // Keep the eased fraction and delta in double precision until the
        // final component. Rounding early shifts thin moving edges.
        double amount = StoryEasing.At(Easing, (time - Start) / (End - Start));
        if (Property == StoryProperty.Colour) return StoryColour.Lerp(From, To, (float)amount);
        float x = Interpolate(From.X, To.X, amount);
        return Property == StoryProperty.VectorScale ? new(x, Interpolate(From.Y, To.Y, amount), 0) : new(x, 0, 0);
    }

    private static float Interpolate(float from, float to, double amount) =>
        (float)(from + ((double)to - from) * amount);
}

// One immutable block of local-time transforms. Arbitrary seeks and very long
// loops cost one binary search per property, independent of repeat count.
public sealed class StorySequence
{
    private readonly StoryCommand[] keys;
    private readonly StoryLoop[] loops;
    public double Start { get; }
    public double End { get; }
    internal double FirstPassEnd { get; }
    internal double VisibleStart { get; }
    internal bool HasScale { get; }
    private readonly double firstFade = double.PositiveInfinity, firstVisibleFade = double.PositiveInfinity;
    private readonly bool startsTransparent;
    public int Count => keys.Length;
    public double Duration => End - Start;

    public StorySequence(List<StoryCommand> commands, StoryLoop[]? children = null)
    {
        loops = children ?? [];
        if (commands.Count == 0 && loops.Length == 0) throw new ArgumentException("Empty command group.");
        keys = commands.ToArray();
        Start = double.PositiveInfinity;
        End = double.NegativeInfinity;
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = keys[i] with { Index = i };
            Start = Math.Min(Start, keys[i].Start);
            End = Math.Max(End, keys[i].End);
            if (keys[i].Property == StoryProperty.Scale) HasScale = true;
            if (keys[i].Property != StoryProperty.Alpha) continue;
            if (keys[i].Start < firstFade)
            {
                firstFade = keys[i].Start;
                startsTransparent = keys[i].From.X == 0;
            }
            if (keys[i].From.X > 0 || keys[i].To.X > 0)
                firstVisibleFade = Math.Min(firstVisibleFade, keys[i].Start);
        }
        FirstPassEnd = End;
        foreach (ref readonly var loop in loops.AsSpan())
        {
            var child = loop.Sequence;
            Start = Math.Min(Start, loop.Offset + child.Start);
            FirstPassEnd = Math.Max(FirstPassEnd, loop.Offset + child.FirstPassEnd);
            End = Math.Max(End, loop.Offset + child.End + child.Duration * (loop.Iterations - 1));
            HasScale |= child.HasScale;
            if (loop.Offset + child.firstFade < firstFade)
            {
                firstFade = loop.Offset + child.firstFade;
                startsTransparent = child.startsTransparent;
            }
            firstVisibleFade = Math.Min(firstVisibleFade, loop.Offset + child.firstVisibleFade);
        }
        // Animation time still starts at the earliest transform, even while invisible.
        VisibleStart = startsTransparent ? firstVisibleFade : Start;
        if (keys.Length > 1) Array.Sort(keys, static (a, b) =>
        {
            int order = (int)a.Property - (int)b.Property;
            if (order == 0) order = a.Start.CompareTo(b.Start);
            return order == 0 ? a.Index - b.Index : order;
        });
        for (int first = 0; first < keys.Length;)
        {
            int next = first + 1;
            while (next < keys.Length && keys[next].Property == keys[first].Property) next++;
            keys[first] = keys[first] with { Index = next };
            first = next;
        }
    }

    internal bool Apply(double ms, ref StoryPose pose, Span<double> stamps, double offset = 0,
        int repeat = 1, bool triggered = false)
    {
        bool applied = false;
        for (int first = 0; first < keys.Length; first = keys[first].Index)
        {
            double origin = offset;
            // Different properties may start partway through an iteration.
            // Retain their last value until that property starts again.
            if (repeat > 1 && Duration > 0)
            {
                double cycle = Math.Floor((ms - offset - keys[first].Start) / Duration);
                origin += Math.Clamp(cycle, 0, repeat - 1) * Duration;
            }
            double local = ms - origin;
            int lo = first, hi = keys[first].Index;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (keys[mid].Start > local) hi = mid;
                else lo = mid + 1;
            }
            if (triggered && lo == first) continue;
            ref readonly var key = ref keys[Math.Max(first, lo - 1)];
            double at = key.Start + origin;
            ref double previous = ref stamps[(int)key.Property];
            // A property has its earliest initial value until a command begins.
            // Once started the latest command wins, including across groups.
            if (previous <= ms ? at > ms || at < previous : at > previous) continue;
            applied = true;
            previous = at;
            var value = key.Value(local);
            switch (key.Property)
            {
                case StoryProperty.X: pose.Position.X = value.X; break;
                case StoryProperty.Y: pose.Position.Y = value.X; break;
                case StoryProperty.Scale: pose.Uniform = value.X; break;
                case StoryProperty.VectorScale: pose.Scale = new(value.X, value.Y); break;
                case StoryProperty.Rotation: pose.Rotation = value.X; break;
                case StoryProperty.Colour: pose.Colour = Vector3.Clamp(value, Vector3.Zero, Vector3.One); break;
                case StoryProperty.Alpha: pose.Alpha = value.X > 1 ? value.X % 1 : value.X; break;
                case StoryProperty.Additive: pose.Additive = value.X > 0; break;
                case StoryProperty.FlipX: pose.FlipX = value.X > 0; break;
                case StoryProperty.FlipY: pose.FlipY = value.X > 0; break;
            }
        }
        if (loops.Length == 0) return applied;
        double iteration = repeat > 1 && Duration > 0
            ? Math.Clamp(Math.Floor((ms - offset - Start) / Duration), 0, repeat - 1) : 0;
        double current = offset + iteration * Duration;
        foreach (ref readonly var loop in loops.AsSpan())
        {
            double origin = current + loop.Offset;
            // A delayed child may still hold values from the preceding parent
            // cycle. The preceding cycle is complete, so this never walks repeats.
            if (iteration > 0 && ms < origin + loop.Sequence.End)
                applied |= loop.Sequence.Apply(ms, ref pose, stamps, origin - Duration, loop.Iterations, triggered);
            applied |= loop.Sequence.Apply(ms, ref pose, stamps, origin, loop.Iterations, triggered);
        }
        return applied;
    }
}

public struct StoryPose
{
    public Vector2 Position, Scale;
    public Vector3 Colour;
    public float Rotation, Alpha;
    public bool Additive;
    public bool ReverseOriginX => (Scale.X < 0) ^ (Uniform < 0);
    public bool ReverseOriginY => (Scale.Y < 0) ^ (Uniform < 0);
    internal bool FlipX, FlipY;
    internal float Uniform;

    internal StoryPose(Vector2 initial)
    {
        Position = initial;
        Scale = Vector2.One;
        Colour = Vector3.One;
        Alpha = Uniform = 1;
    }

    internal void Finish()
    {
        Scale.X *= FlipX ? -Uniform : Uniform;
        Scale.Y *= FlipY ? -Uniform : Uniform;
    }
}
