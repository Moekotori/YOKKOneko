using System.Globalization;
using MoonSharp.Interpreter;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

internal sealed class ActorCommands(NoteSkinLua lua)
{
    private static readonly (string Name, ActorEvent Trigger)[] Events =
    [
        ("Init", ActorEvent.Init), ("On", ActorEvent.Init), ("Press", ActorEvent.Press), ("Lift", ActorEvent.Lift),
        ("W1", ActorEvent.W1), ("W2", ActorEvent.W2), ("W3", ActorEvent.W3), ("W4", ActorEvent.W4),
        ("W5", ActorEvent.W5), ("Miss", ActorEvent.Miss), ("HoldingOn", ActorEvent.Holding),
        ("RollOn", ActorEvent.Holding)
    ];
    private const string Methods = "x y xy addx addy zoom zoomx zoomy zoomto zoomtowidth zoomtoheight rotationx rotationy rotationz diffuse diffusealpha " +
        "visible setstate effectclock effectperiod effectoffset effectmagnitude effectcolor1 effectcolor2 spin pulse bob " +
        "bounce wag diffuseshift diffuseblink diffuseramp glowshift stopeffect linear accelerate decelerate sleep " +
        "blend animate pause play stoptweening finishtweening effecttiming queuecommand playcommand " +
        "SetUpdateFunction SetUpdateFunctionInterval";
    private static readonly HashSet<string> Supported = Methods.Split(' ').ToHashSet();

    public ActorTrack[]? Read(Table actor)
    {
        List<ActorTrack> tracks = [];
        List<ActorOp> ops = [];
        Queue<string> next = new();
        Table? self = null;
        foreach (string axis in new[] { "X", "Y", "Z" })
            if (actor.Get("BaseRotation" + axis) is { Type: DataType.Number } angle)
                ops.Add(new("rotation" + axis.ToLowerInvariant(), Limited(angle.Number)));
        foreach (var (name, trigger) in Events)
        {
            next.Clear();
            next.Enqueue(name);
            var seen = new Dictionary<string, int>();
            while (next.TryDequeue(out string? current) && seen.Count < 12 && ops.Count < 64)
            {
                if (!seen.TryAdd(current, ops.Count))
                {
                    int first = seen[current];
                    float Time(IEnumerable<ActorOp> values) => values.Where(op => op.Key is "sleep" or "linear" or
                        "accelerate" or "decelerate").Sum(op => Math.Max(0, op.X));
                    float cycle = Time(ops.Skip(first));
                    if (cycle > .001f) ops.Insert(0, new("repeat", Time(ops.Take(first)), cycle));
                    break;
                }
                DynValue command = actor.Get(current + "Command");
                if (command.Type == DataType.String && command.String.Length <= 4096)
                {
                    foreach (string item in command.String.Split(';', StringSplitOptions.TrimEntries))
                    {
                        var fields = item.Replace("color(", "").TrimEnd(')').Split(',', StringSplitOptions.TrimEntries);
                        string method = fields[0].ToLowerInvariant();
                        if (!Supported.Contains(method) || ops.Count >= 64) continue;
                        string[] args = fields.Skip(1).Select(s => s.Trim('"', '\'')).ToArray();
                        if (method is "queuecommand" or "playcommand" && args.Length > 0) next.Enqueue(args[0]);
                        else ops.Add(Parse(method, args));
                    }
                }
                else if (command.Type == DataType.Function)
                {
                    self ??= Receiver(ops, next);
                    lua.Run(command, DynValue.NewTable(self));
                }
            }
            if (ops.Count == 0) continue;
            tracks.Add(new(trigger, ops.ToArray()));
            ops.Clear();
        }
        return tracks.Count == 0 ? null : tracks.ToArray();
    }

    private Table Receiver(List<ActorOp> ops, Queue<string> next)
    {
        var self = lua.NewTable();
        foreach (string key in Supported)
            self[key] = DynValue.NewCallback((_, args) =>
            {
                if (key is "SetUpdateFunction" or "SetUpdateFunctionInterval") return DynValue.NewTable(self);
                if (ops.Count < 64)
                {
                    var value = args[1];
                    if (key is "queuecommand" or "playcommand" && value.Type == DataType.String && value.String.Length <= 80)
                        next.Enqueue(value.String);
                    else if (value.Type == DataType.Table)
                        ops.Add(new(key, Read(value.Table.Get(1)), Read(value.Table.Get(2)), Read(value.Table.Get(3)), Read(value.Table.Get(4), 1)));
                    else if (value.Type == DataType.String)
                        ops.Add(Parse(key, value.String.Length <= 128 ? value.String.Split(',') : []));
                    else ops.Add(new(key, Read(value), Read(args[2]), Read(args[3]), Read(args[4], 1)));
                }
                return DynValue.NewTable(self);
            });
        return self;
    }

    private static float Limited(double d) => double.IsFinite(d) ? (float)Math.Clamp(d, -10000, 10000) : 0;
    private static float Read(DynValue v, float fallback = 0) => v.Type switch
    {
        DataType.Number => Limited(v.Number), DataType.Boolean => v.Boolean ? 1 : 0, _ => fallback
    };

    public static ActorOp Color(string text) => Parse("diffuse", text.Split(','));

    private static ActorOp Parse(string key, string[] args)
    {
        if (args.Length > 0 && args[0].StartsWith('#') &&
            uint.TryParse(args[0].AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint c))
        {
            if (args[0].Length == 7) c = c << 8 | 255;
            return new(key, (c >> 24) / 255f, (c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f);
        }
        float N(int i, float fallback = 0) => i >= args.Length ? fallback :
            args[i] is "beat" or "beatnooffset" or "true" ? 1 :
            double.TryParse(args[i], CultureInfo.InvariantCulture, out double d) ? Limited(d) : fallback;
        return new(key, N(0), N(1), N(2), N(3, 1));
    }

    public static AtlasAnimation? Frames(Table actor, int count)
    {
        var frames = actor.Get("Frames").Table;
        List<(int, double)> list = [];
        for (int i = 0; i < 256; i++)
        {
            var frame = frames?.Get(i + 1).Table;
            string suffix = i.ToString("D4", CultureInfo.InvariantCulture);
            var cell = frame?.Get("Frame") ?? actor.Get("Frame" + suffix);
            var delay = frame?.Get("Delay") ?? actor.Get("Delay" + suffix);
            if (cell.Type != DataType.Number || delay.Type != DataType.Number || !(delay.Number > 0 && delay.Number <= 600)
                || !(cell.Number >= 0 && cell.Number < count)) break;
            list.Add(((int)cell.Number, delay.Number));
        }
        return EtternaAnimation.Build(list, actor.Get("Loop") is not { Type: DataType.Boolean, Boolean: false });
    }
}
