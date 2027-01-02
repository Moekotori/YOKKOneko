using System.Numerics;

namespace YokkoNeko.Runtime.Play;

public enum MappingLesson { Singles, Outer, Thumb, Pairs, Triples }

// One attempt lasts from the first press to the last release. A chord must
// overlap, but there is no timing window. Extra keys invalidate the attempt.
public sealed class SevenKeyPractice
{
    private readonly List<int> prompts = new();
    private readonly List<int> missed = new();
    private readonly Random random;
    private bool retry, matched;
    private int extras, closest;

    public int Count => prompts.Count;
    public int Completed { get; private set; }
    public int FirstTry { get; private set; }
    public int Streak { get; private set; }
    public int Held { get; private set; }
    public int Wrong { get; private set; }
    public bool Incomplete { get; private set; }
    public bool ReadyToRelease => matched && extras == 0;
    public int Missed => missed.Count;
    public int Prompt(int ahead = 0) => ahead >= 0 && ahead < Count - Completed ? prompts[Completed + ahead] : 0;

    public SevenKeyPractice(MappingLesson lesson, Random? random = null)
    {
        this.random = random ?? Random.Shared;
        // Short sets repeat in balanced blocks. Each possible pair or triple
        // appears exactly once in the corresponding full chord set.
        var block = new List<int>();
        for (int mask = 1; mask < 128; mask++)
        {
            int size = BitOperations.PopCount((uint)mask);
            if (lesson switch
            {
                MappingLesson.Singles => size == 1,
                MappingLesson.Outer => size == 2 && (mask & 0b1000001) != 0,
                MappingLesson.Thumb => size == 2 && (mask & 0b0001000) != 0,
                MappingLesson.Pairs => size == 2,
                MappingLesson.Triples => size == 3,
                _ => throw new ArgumentOutOfRangeException(nameof(lesson))
            }) block.Add(mask);
        }
        int rounds = block.Count <= 7 ? 3 : 1;
        for (int i = 0; i < rounds; i++) AppendBlock(block);
    }

    private void AppendBlock(List<int> block)
    {
        var items = block.ToArray();
        random.Shuffle(items);
        if (prompts.Count > 0 && prompts[^1] == items[0])
            (items[0], items[1]) = (items[1], items[0]);
        prompts.AddRange(items);
    }

    public void Release()
    {
        Held = extras = closest = Wrong = 0;
        Incomplete = matched = false;
    }

    public void Review()
    {
        if (Completed != Count || missed.Count == 0) return;
        prompts.Clear();
        AppendBlock(missed);
        missed.Clear();
        Completed = FirstTry = Streak = 0;
        retry = false;
        Release();
    }

    public void Input(int lane, bool down)
    {
        if ((uint)lane >= 7 || Completed == Count) return;
        int bit = 1 << lane;
        if (((Held & bit) != 0) == down) return;
        int target = Prompt();
        if (Held == 0)
        {
            Wrong = 0;
            Incomplete = false;
        }
        Held ^= bit;
        extras |= Held & ~target;
        if (BitOperations.PopCount((uint)Held) > BitOperations.PopCount((uint)closest)) closest = Held;
        if (Held == target) matched = true;
        if (Held != 0)
        {
            Wrong = extras;
            return;
        }
        if (!matched || extras != 0)
        {
            Incomplete = extras == 0;
            Wrong = Incomplete ? target & ~closest : extras;
            Streak = 0;
            retry = true;
        }
        else
        {
            if (retry)
            {
                if (!missed.Contains(target)) missed.Add(target);
            }
            else
            {
                FirstTry++;
                Streak++;
            }
            Completed++;
            retry = false;
        }
        matched = false;
        closest = extras = 0;
    }
}
