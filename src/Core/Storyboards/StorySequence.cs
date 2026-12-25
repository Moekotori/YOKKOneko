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
        return Vector3.Lerp(From, To, StoryEasing.At(Easing, (time - Start) / (End - Start)));
    }
}

// One immutable block of local-time transforms. Arbitrary seeks and very long
// loops cost one binary search per property, independent of repeat count.
public sealed class StorySequence
{
    private readonly StoryCommand[] keys;
    public double Start { get; }
    public double End { get; }
    public int Count => keys.Length;
    public double Duration => End - Start;

    public StorySequence(List<StoryCommand> commands)
    {
        if (commands.Count == 0) throw new ArgumentException("Empty command group.");
        keys = commands.ToArray();
        Start = double.PositiveInfinity;
        End = double.NegativeInfinity;
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = keys[i] with { Index = i };
            Start = Math.Min(Start, keys[i].Start);
            End = Math.Max(End, keys[i].End);
        }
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
        return applied;
    }
}

public struct StoryPose
{
    public Vector2 Position, Scale;
    public Vector3 Colour;
    public float Rotation, Alpha;
    public bool Additive;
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
