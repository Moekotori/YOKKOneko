using System.Numerics;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Storyboards;

public readonly record struct StoryDraw(StoryLayer Layer, int Image, Vector2 Origin, StoryPose Pose);

// One cursor per play session. Only trigger history is stateful. All transforms
// and animation frames are evaluated directly at the supplied chart time.
public sealed class StoryboardPlayer
{
    public Storyboard Board { get; }
    private readonly int[] visible, matches, first, next;
    private readonly double[] fired, groupTimes;
    private readonly StoryDraw[] draws;
    private readonly record struct Signal(double Time, StoryEvent Event, byte Normal = 0, byte Addition = 0,
        byte Effects = 0, int Index = 0);
    private readonly Signal[] pending;
    private int queued;
    private bool passing = true;
    public int DroppedSignals { get; private set; }
    public bool HasTriggers => pending.Length > 0;

    public StoryboardPlayer(Storyboard board)
    {
        Board = board;
        visible = new int[board.Sprites.Length];
        draws = new StoryDraw[Math.Min(8192, visible.Length)];
        pending = board.TriggerCount == 0 ? [] : new Signal[512];
        first = board.TriggerCount == 0 ? [] : new int[visible.Length];
        next = new int[board.TriggerCount];
        fired = new double[board.TriggerCount];
        groupTimes = new double[board.GroupCount];
        matches = new int[board.TriggerCount];
        Reset();
    }

    public void Reset()
    {
        queued = DroppedSignals = 0;
        passing = true;
        Array.Fill(first, -1);
        Array.Fill(fired, double.NegativeInfinity);
        Array.Fill(groupTimes, double.NegativeInfinity);
    }

    // Input only enqueues bounded value types. Window lookups happen when drawing.
    public void Hit(double at, in HitSample hit, in TimingChange point)
    {
        if (!HasTriggers) return;
        byte normal = hit.Normal is >= 1 and <= 3 ? hit.Normal : point.SampleSet;
        byte addition = hit.Addition is >= 1 and <= 3 ? hit.Addition : normal;
        Queue(new(at, StoryEvent.Hit, normal, addition, hit.Flags,
            hit.SampleIndex > 0 ? hit.SampleIndex : point.SampleIndex));
    }

    public void SetPassing(double at, bool value)
    {
        if (passing == value) return;
        passing = value;
        if (HasTriggers) Queue(new(at, value ? StoryEvent.Passing : StoryEvent.Failing));
    }

    private void Queue(Signal signal)
    {
        if (queued == pending.Length) { DroppedSignals++; return; }
        pending[queued++] = signal;
    }

    private void Fire(in Signal signal)
    {
        int count = Board.Windows.Find(signal.Time, matches);
        for (int i = 0; i < count; i++)
        {
            int id = matches[i];
            ref readonly var item = ref Board.Triggers[id];
            ref readonly var trigger = ref item.Command;
            if (trigger.Event == StoryEvent.HitSound)
            {
                if (signal.Event != StoryEvent.Hit ||
                    trigger.Normal != 0 && trigger.Normal != signal.Normal ||
                    trigger.Addition != 0 && (trigger.Addition != signal.Addition || (signal.Effects & 14) == 0) ||
                    trigger.Effect != 0 && (trigger.Effect & signal.Effects) == 0 ||
                    trigger.SampleIndex != 0 && trigger.SampleIndex != signal.Index) continue;
            }
            else if (trigger.Event != signal.Event) continue;
            if (double.IsNegativeInfinity(fired[id]))
            {
                next[id] = first[item.Sprite];
                first[item.Sprite] = id;
            }
            fired[id] = signal.Time;
            if (item.Group >= 0) groupTimes[item.Group] = signal.Time;
        }
    }

    public ReadOnlySpan<StoryDraw> Frame(double ms)
    {
        int retained = 0;
        for (int i = 0; i < queued; i++)
        {
            if (pending[i].Time <= ms) Fire(pending[i]);
            else pending[retained++] = pending[i];
        }
        queued = retained;
        int count = Board.Lifetimes.Find(ms, visible);
        visible.AsSpan(0, count).Sort();
        int written = 0;
        Span<double> stamps = stackalloc double[(int)StoryProperty.FlipY + 1];
        for (int i = 0; i < count && written < draws.Length; i++)
        {
            int index = visible[i];
            var sprite = Board.Sprites[index];
            if (ms >= sprite.End || !Storyboard.LayerEnabled(sprite.Layer, passing)) continue;
            stamps.Fill(double.PositiveInfinity);
            var pose = new StoryPose(sprite.Position);
            sprite.Commands?.Apply(ms, ref pose, stamps);
            foreach (ref readonly var loop in sprite.Loops.AsSpan())
                loop.Sequence.Apply(ms, ref pose, stamps, loop.Offset, loop.Iterations);
            double start = sprite.TriggerOnly ? double.NegativeInfinity : sprite.Start;
            if (sprite.Triggers.Length > 0)
            {
                // Keep only active effects and transforms which still hold a
                // property. Dense hit-effect scripts can have thousands of
                // short, mutually replacing trigger windows on a single sprite.
                ref int link = ref first[index];
                while (link >= 0)
                {
                    int id = link;
                    ref readonly var item = ref Board.Triggers[id];
                    var sequence = item.Command.Sequence;
                    double elapsed = ms - fired[id];
                    bool expired = sprite.TriggerOnly && (elapsed >= sequence.End ||
                        item.Group >= 0 && fired[id] < groupTimes[item.Group]);
                    if (!expired && elapsed >= 0 && elapsed >= sequence.Start)
                    {
                        if (sprite.TriggerOnly) start = Math.Max(start, fired[id]);
                        bool applied = sequence.Apply(ms, ref pose, stamps, fired[id], triggered: true);
                        expired = !sprite.TriggerOnly && !applied && elapsed >= sequence.End;
                    }
                    if (expired)
                    {
                        link = next[id];
                        fired[id] = double.NegativeInfinity;
                    }
                    else link = ref next[id];
                }
            }
            if (double.IsNegativeInfinity(start) || pose.Alpha <= 0) continue;
            pose.Finish();
            if (pose.Scale.X == 0 || pose.Scale.Y == 0) continue;
            draws[written++] = new(sprite.Layer, sprite.FrameAt(ms - start), sprite.Origin, pose);
        }
        return draws.AsSpan(0, written);
    }
}
