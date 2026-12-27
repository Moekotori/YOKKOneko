using MoonSharp.Interpreter;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

// One consumer on the presentation worker. Script closures and their local state
// survive updates. Rebuild them on a rewind, never replay an entire song to seek.
public sealed class LiveNoteSkin
{
    private sealed record Bound(ActorScript Script, Table Root, Table?[] Outputs);
    private readonly ScriptedActors source;
    private readonly List<Bound> roots = [];
    private NoteSkinLua lua = null!;
    private Table param = null!;
    private ActorClock previous;
    private long allocation;
    private bool started;
    private static readonly string[] Grades = ["W1", "W2", "W3", "W4", "W5", "Miss"];

    public LiveNoteSkin(ScriptedActors source)
    {
        if (source.Slots is < 1 or > 128 || source.Programs.Length > 48 || source.Loaders.Length > 12)
            throw new InvalidDataException("issue.skin.scripts");
        this.source = source;
        Reset();
    }

    private void Reset()
    {
        roots.Clear();
        lua = new(source.Loaders, new(source.Metrics, StringComparer.OrdinalIgnoreCase), true);
        param = lua.NewTable();
        lua.Clock["param"] = param;
        param["Player"] = "PlayerNumber_P1";
        param["PlayerNumber"] = "PlayerNumber_P1";
        foreach (var entry in source.Programs)
        {
            if (entry.Lane is < 0 or > 6 || entry.FirstSlot < 0 || entry.FirstSlot > source.Slots - entry.Paths.Length) continue;
            lua.Context(entry.Button, entry.Element);
            var actor = entry.Source == null ? lua.Load() : lua.Actor(entry.Source);
            if (actor == null || lua.Bind(actor) is not { } root) continue;
            var outputs = new Table?[entry.Paths.Length];
            for (int i = 0; i < outputs.Length; i++)
            {
                Table? target = root;
                foreach (int index in entry.Paths[i]) target = target?.Get("children").Table?.Get(index).Table;
                outputs[i] = target?.Get("props").Table;
            }
            roots.Add(new(entry, root, outputs));
        }
        allocation = 0;
        started = false;
        previous = default;
    }

    public void Update(ActorClock input, ActorOverride[] output)
    {
        if (output.Length != source.Slots) throw new ArgumentException("issue.skin.layout", nameof(output));
        if (started && (input.Seconds < previous.Seconds || allocation > 96L << 20)) Reset();
        Array.Clear(output);
        long before = GC.GetAllocatedBytesForCurrentThread();
        lua.BeginFrame();
        var clock = lua.Clock;
        clock["beat"] = input.Beats;
        clock["seconds"] = input.Seconds;
        clock["bpm"] = input.Bpm;
        clock["delta"] = started ? Math.Clamp(input.Seconds - previous.Seconds, 0, .25) : 0;
        clock["beatChanged"] = !started || Math.Floor(input.Beats) != Math.Floor(previous.Beats);
        clock["comboChanged"] = input.Combo != previous.Combo;
        param["Beat"] = input.Beats;
        param["Combo"] = input.Combo;
        param["OldCombo"] = previous.Combo;
        for (int i = roots.Count - 1; i >= 0; i--)
        {
            if (lua.FrameBudgetExhausted) break;
            var (script, root, outputs) = roots[i];
            int lane = script.Lane, mask = 1 << lane;
            lua.Context(script.Button, script.Element);
            clock["press"] = (input.Down & mask) != 0 && (previous.Down & mask) == 0;
            clock["lift"] = (previous.Down & mask) != 0 && (input.Down & mask) == 0;
            clock["holdOn"] = (input.Holding & mask) != 0 && (previous.Holding & mask) == 0;
            clock["holdOff"] = (previous.Holding & mask) != 0 && (input.Holding & mask) == 0;
            byte hit = input.Hit(lane);
            string grade = Grades[Math.Clamp((hit & 7) - 1, 0, 5)];
            clock["judged"] = hit != 0 && hit != previous.Hit(lane);
            clock["grade"] = grade;
            param["TapNoteScore"] = "TapNoteScore_" + grade;
            param["FirstTrack"] = lane;
            param["Button"] = script.Button;
            param["Down"] = (input.Down & mask) != 0;
            param["Holding"] = (input.Holding & mask) != 0;
            if (!lua.Tick(root))
            {
                roots.RemoveAt(i);
                continue;
            }
            for (int j = 0; j < outputs.Length; j++)
                if (outputs[j] is { } props) output[script.FirstSlot + j] = Pose(props);
        }
        previous = input;
        started = true;
        allocation += GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private static ActorOverride Pose(Table props)
    {
        float? Number(string key) => props.Get(key) is { Type: DataType.Number } n && double.IsFinite(n.Number)
            ? (float)Math.Clamp(n.Number, -10000, 10000) : null;
        return new(Number("x"), Number("y"), Number("zoomx"), Number("zoomy"), Number("rotationx"),
            Number("rotationy"), Number("rotationz"), Number("r"), Number("g"), Number("b"),
            props.Get("hidden").Boolean ? 0 : Number("alpha"), (int?)Number("state"));
    }
}
