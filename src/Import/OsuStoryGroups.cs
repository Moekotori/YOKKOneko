using YokkoNeko.Core.Storyboards;
using static YokkoNeko.Import.OsuReader;
using static YokkoNeko.Import.OsuStoryCommands;

namespace YokkoNeko.Import;

// Reuse the indentation stack across elements. A group's time is relative
// to its parent. Only the outermost level gets the legacy beatmap offset.
internal sealed class OsuStoryGroups(int offset)
{
    private sealed class Level
    {
        public int Depth;
        public double Start;
        public int Repeat;
        public StoryTrigger Trigger;
        public readonly List<StoryCommand> Keys = [];
        public readonly List<StoryLoop> Loops = [];

        public StorySequence? Compile()
        {
            if (Keys.Count == 0 && Loops.Count == 0) return null;
            var sequence = new StorySequence(Keys, Loops.ToArray());
            Keys.Clear();
            Loops.Clear();
            return sequence;
        }
    }

    private readonly Level[] stack = Enumerable.Range(0, 9).Select(_ => new Level()).ToArray();
    private readonly List<StoryTrigger> triggers = [];
    private int top, ignoreDepth;
    private int remaining = 2_000_000;
    public bool Full => remaining <= 0;

    public bool Read(int depth, ReadOnlySpan<char> type, ReadOnlySpan<char> line)
    {
        if (ignoreDepth > 0 && depth > ignoreDepth) return true;
        ignoreDepth = 0;
        while (top > 0 && stack[top].Depth >= depth) Pop();
        int shift = top == 0 ? offset : 0;
        if (type is "L" or "T")
        {
            ignoreDepth = depth;
            if (Full || top + 1 == stack.Length) return false;
            var next = stack[top + 1];
            next.Depth = depth;
            if (type is "L")
            {
                if (!Number(Next(ref line), out double start) || !int.TryParse(Next(ref line), out int count)
                    || count is < 0 or > 1_000_000) return false;
                next.Start = start + shift;
                next.Repeat = Math.Max(1, count);
            }
            else
            {
                if (top != 0 || !Trigger(line, shift, out next.Trigger)) return false;
                next.Repeat = 0;
            }
            top++;
            ignoreDepth = 0;
            return true;
        }
        if (Full) return false;
        var keys = stack[top].Keys;
        int before = keys.Count;
        if (!Parse(type, line, shift, keys, remaining))
        {
            keys.RemoveRange(before, keys.Count - before);
            return false;
        }
        remaining -= keys.Count - before;
        return true;
    }

    private void Pop()
    {
        var current = stack[top--];
        if (current.Compile() is not { } sequence) return;
        if (current.Repeat == 0) triggers.Add(current.Trigger with { Sequence = sequence });
        else stack[top].Loops.Add(new(current.Start, current.Repeat, sequence));
    }

    public (StorySequence? Commands, StoryTrigger[] Triggers) Finish()
    {
        while (top > 0) Pop();
        ignoreDepth = 0;
        var result = (stack[0].Compile(), triggers.ToArray());
        triggers.Clear();
        return result;
    }
}
