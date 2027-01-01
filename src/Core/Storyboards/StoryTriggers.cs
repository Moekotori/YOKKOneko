using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Storyboards;

// One writer queues gameplay signals. Publication copies only value types.
// The drawing side owns all active effects, groups and trigger cursors.
internal sealed class StoryTriggers
{
    private readonly Storyboard board;
    private readonly int[] matches, first, next, effects, groupOwner;
    private readonly double[] fired;
    private readonly record struct Signal(double Time, StoryEvent Event, byte Normal = 0, byte Addition = 0,
        byte Effects = 0, int Index = 0);
    private readonly Signal[] pending, published;
    private int keyMask;
    public BgaKeyPlayer? Keys { get; }
    private int queued, available, effectCount;
    private bool passing = true, publishedPassing = true, framePassing = true;
    public int DroppedSignals { get; private set; }
    public bool HasSignals => pending.Length != 0;
    private bool HasTriggers => board.TriggerCount > 0;

    public bool Passing => framePassing;
    public double LastMiss { get; private set; }
    public ReadOnlySpan<int> ActiveSprites => effects.AsSpan(0, effectCount);

    public StoryTriggers(Storyboard board)
    {
        this.board = board;
        if (board.Bga?.Keys is { } map) Keys = new(map);
        bool transitions = HasTriggers || board.Bga?.HasPoor == true || Keys != null ||
            board.Sprites.Any(s => s.Layer is StoryLayer.Pass or StoryLayer.Fail);
        pending = transitions ? new Signal[512] : [];
        published = new Signal[pending.Length];
        first = HasTriggers ? new int[board.Sprites.Length + board.Videos.Length] : [];
        effects = new int[board.Sprites.Count(s => s.TriggerOnly)];
        next = new int[board.TriggerCount];
        fired = new double[board.TriggerCount];
        groupOwner = new int[board.GroupCount];
        matches = new int[board.TriggerCount];
        Reset();
    }

    public void Reset()
    {
        queued = available = effectCount = DroppedSignals = 0;
        LastMiss = double.NegativeInfinity;
        keyMask = 0;
        Keys?.Reset();
        passing = publishedPassing = framePassing = true;
        Array.Fill(first, -1);
        Array.Fill(fired, double.NegativeInfinity);
        Array.Fill(groupOwner, -1);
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

    public void Miss(double at)
    {
        if (board.Bga?.HasPoor != true || queued > 0 && pending[queued - 1] is { Event: StoryEvent.Miss } prior &&
            prior.Time == at) return;
        // Same-time chord misses share one flash. Keep the most recent deadline
        // when rebuilding a dense, completely unplayed replay section.
        if (queued == pending.Length) { queued--; DroppedSignals++; }
        Queue(new(at, StoryEvent.Miss));
    }

    public void Key(in PlayInput input)
    {
        if (Keys == null) return;
        int mask = input.RegripCode > 0 ? input.RegripCode - 1 :
            input.Down ? keyMask | (1 << input.Lane) : keyMask & ~(1 << input.Lane);
        mask &= (1 << PlayChart.MaxLanes) - 1;
        if (mask == keyMask) return;
        keyMask = mask;
        if (queued == pending.Length) { queued--; DroppedSignals++; }
        Queue(new(input.TimeMs, StoryEvent.KeyState, Index: mask));
    }

    public void SetPassing(double at, bool value)
    {
        if (passing == value) return;
        passing = value;
        if (pending.Length != 0 && board.Bga == null)
            Queue(new(at, value ? StoryEvent.Passing : StoryEvent.Failing));
    }

    private void Queue(Signal signal)
    {
        if (queued == pending.Length) { DroppedSignals++; return; }
        pending[queued++] = signal;
    }

    private void Fire(in Signal signal)
    {
        if (signal.Event == StoryEvent.KeyState)
        {
            Keys?.Change(signal.Time, signal.Index);
            return;
        }
        if (signal.Event == StoryEvent.Miss) LastMiss = signal.Time;
        if (signal.Event is StoryEvent.Passing or StoryEvent.Failing)
            framePassing = signal.Event == StoryEvent.Passing;
        int count = board.Windows.Find(signal.Time, matches);
        // Adjacent inclusive windows can share a timestamp. Resolve ties
        // consistently by declaration order, independent of the interval tree.
        if (groupOwner.Length > 0 && count > 1) matches.AsSpan(0, count).Sort();
        for (int i = 0; i < count; i++)
        {
            int id = matches[i];
            ref readonly var item = ref board.Triggers[id];
            ref readonly var trigger = ref item.Command;
            if (trigger.Event == StoryEvent.HitSound)
            {
                if (signal.Event != StoryEvent.Hit ||
                    trigger.Normal != 0 && trigger.Normal != signal.Normal ||
                    trigger.Addition != 0 && trigger.Addition != signal.Addition ||
                    trigger.Effect != 0 && (trigger.Effect & signal.Effects) == 0 ||
                    trigger.SampleIndex >= 0 && trigger.SampleIndex != signal.Index) continue;
            }
            else if (trigger.Event != signal.Event) continue;
            if (double.IsNegativeInfinity(fired[id]))
            {
                ref int head = ref first[item.Target];
                if (head < 0 && item.Target < board.Sprites.Length && board.Sprites[item.Target].TriggerOnly)
                    effects[effectCount++] = item.Target;
                next[id] = head;
                head = id;
            }
            fired[id] = signal.Time;
            if (item.Group >= 0) groupOwner[item.Group] = id;
        }
    }

    // Called at the frame hand-off only. Subsequent key events can fill pending
    // while the renderer is evaluating a complex storyboard from published.
    public void Publish()
    {
        publishedPassing = passing;
        if (queued == 0) return;
        int take = Math.Min(queued, published.Length - available);
        pending.AsSpan(0, take).CopyTo(published.AsSpan(available));
        available += take;
        DroppedSignals += queued - take;
        queued = 0;
    }

    public void Advance(double ms)
    {
        int retained = 0;
        for (int i = 0; i < available; i++)
        {
            if (published[i].Time <= ms) Fire(published[i]);
            else published[retained++] = published[i];
        }
        available = retained;
        if (retained == 0) framePassing = publishedPassing;
    }

    public void Prune()
    {
        for (int i = effectCount - 1; i >= 0; i--)
            if (first[effects[i]] < 0) effects[i] = effects[--effectCount];
    }

    public void Apply(int target, double ms, bool transient, ref double start,
        ref StoryPose pose, Span<double> stamps)
    {
        ref int link = ref first[target];
        while (link >= 0)
        {
            int id = link;
            ref readonly var item = ref board.Triggers[id];
            var sequence = item.Command.Sequence;
            double elapsed = ms - fired[id];
            bool expired = transient && elapsed >= sequence.End ||
                item.Group >= 0 && groupOwner[item.Group] != id;
            if (!expired && elapsed >= 0 && elapsed >= sequence.Start)
            {
                if (transient) start = Math.Max(start, fired[id]);
                bool applied = sequence.Apply(ms, ref pose, stamps, fired[id], triggered: true);
                expired = !transient && !applied && elapsed >= sequence.End;
            }
            if (expired)
            {
                link = next[id];
                fired[id] = double.NegativeInfinity;
            }
            else link = ref next[id];
        }
    }
}
