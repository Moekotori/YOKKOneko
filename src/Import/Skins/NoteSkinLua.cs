using System.Text.RegularExpressions;
using MoonSharp.Interpreter;

namespace YokkoNeko.Import.Skins;

// Per-import or presentation VM. Skin chunks see only the whitelisted table, never CLR objects,
// module loaders, files, coroutine controls, debug hooks or a host callback to run code.
internal sealed class NoteSkinLua
{
    private readonly Script vm = new(CoreModules.Math | CoreModules.TableIterators | CoreModules.Metatables |
        CoreModules.Basic | CoreModules.Coroutine);
    private readonly Table env;
    private readonly Dictionary<string, DynValue?> chunks = new();
    private readonly DynValue? loader;
    private readonly DynValue runner;
    private Coroutine? thread;
    private int remaining = 600000;
    private long allocated;
    private readonly Table clock;
    private readonly DynValue? setup, update;
    private const string Bootstrap = """
        local meta = {}
        meta.__concat = function(a,b)
            for k,v in pairs(b) do a[k]=v end
            return a
        end
        local function actor(t) return setmetatable(t,meta) end
        local api = {math=math, pairs=pairs, ipairs=ipairs, Def={}, Sprite={}, NOTESKIN={}, GAMESTATE={},
            assert=assert, type=type, tostring=tostring, tonumber=tonumber, error=error}
        api.Def.Sprite=actor
        api.Def.Model=actor
        api.Def.Actor=actor
        api.Def.ActorFrame=actor
        api.Def.Quad=function(t) t.Quad=true return actor(t) end
        api.Var=function(key) return api[key] end
        api.LoadActor=function(path) return actor{Texture=path, LoadElement=true} end
        api.LoadActorWithParams=api.LoadActor
        api.Color=function(...) return {...} end
        api.GAMESTATE.IsSideJoined=function(_,p) return p=="PlayerNumber_P1" end
        local clock = {seconds=0, beat=0, bpm=120, down=false, holding=false}
        local function seconds() return clock.seconds end
        local function beat() return clock.beat end
        api.GAMESTATE.GetSongPosition=function() return api.GAMESTATE end
        api.GAMESTATE.GetCurMusicSeconds=seconds
        api.GAMESTATE.GetMusicSeconds=seconds
        api.GAMESTATE.GetSongBeat=beat
        api.GAMESTATE.GetSongBeatVisible=beat
        api.GAMESTATE.GetCurBPS=function() return clock.bpm/60 end
        api.GAMESTATE.GetSongBPS=api.GAMESTATE.GetCurBPS
        api.GetTimeSinceStart=seconds
        api.GetMusicSeconds=seconds
        api.GetSongBeat=beat
        api.scale=function(n,a,b,c,d) if b==a then return c end return c+(n-a)*(d-c)/(b-a) end
        api.clamp=function(n,a,b) return math.min(math.max(n,a),b) end
        api.lerp=function(t,a,b) return a+(b-a)*t end
        api.NOTESKIN.GetPath=function(_,b,e) return (b or "").." "..(e or "") end
        api.NOTESKIN.LoadActor=function(_,b,e) return api.LoadActor(api.NOTESKIN:GetPath(b,e)) end
        api.Sprite.LinearFrames=function(n,t)
            local f={}
            for i=1,math.min(256,n) do f[i]={Frame=i-1,Delay=t/n} end
            return f
        end
        api.table={insert=function(t,v) t[#t+1]=v end}
        local skin = {}
        skin.Redir=function(b,e) return b,e end
        skin.Load=function()
            local b,e=skin.Redir(api.Button,api.Element)
            local t=api.NOTESKIN:LoadActor(b,e)
            if skin.PartsToRotate and skin.PartsToRotate[api.Element] and skin.Rotate then
                t.BaseRotationZ=skin.Rotate[api.Button]
            end
            return t
        end
        skin.CommonLoad=skin.Load
        local function dispatch(f,arg)
            while true do
                local result=f(arg)
                f,arg=coroutine.yield(result)
            end
        end
        return api,skin,dispatch,clock
        """;

    public NoteSkinLua(EtternaLayers layers) : this(layers.Scripts, layers.Metrics, false) { }

    public NoteSkinLua(IReadOnlyList<string> scripts, Dictionary<string, string> metrics, bool live)
    {
        var values = vm.DoString(Bootstrap).Tuple;
        clock = values[3].Table;
        if (live)
        {
            var functions = vm.DoString(LiveActorTimeline.Code + "\n" + LiveActorApi.Code).Tuple;
            setup = functions[0];
            update = functions[1];
        }
        runner = values[2];
        env = values[0].Table;
        env["color"] = DynValue.NewCallback((_, args) =>
        {
            if (args[0].String is not { Length: <= 128 } text) return DynValue.Nil;
            var rgba = ActorCommands.Color(text);
            var value = NewTable();
            value[1] = rgba.X;
            value[2] = rgba.Y;
            value[3] = rgba.Z;
            value[4] = rgba.W;
            return DynValue.NewTable(value);
        });
        env["SpriteOnly"] = false;
        env["Player"] = "PlayerNumber_P1";
        env["string"] = new Table(vm);
        env.Get("string").Table["find"] = DynValue.NewCallback((_, args) =>
        {
            int at = (args[0].String ?? "").IndexOf(args[1].String ?? "", StringComparison.Ordinal);
            return at < 0 ? DynValue.Nil : DynValue.NewNumber(at + 1);
        });
        var notes = env.Get("NOTESKIN").Table;
        notes["GetMetricA"] = DynValue.NewCallback((_, args) =>
            DynValue.NewString(metrics.GetValueOrDefault(args[1].String + "." + args[2].String, "")));
        notes["GetMetric"] = notes.Get("GetMetricA");
        var skin = values[1];
        foreach (string code in scripts.Reverse())
        {
            var next = Run(Compile(code), skin);
            if (next?.Type == DataType.Table) skin = next;
        }
        var load = skin.Table.Get("Load");
        if (scripts.Count > 0 && load.Type == DataType.Function) loader = load;
    }

    public void Context(string button, string element)
    {
        env["Button"] = button;
        env["Element"] = element;
    }

    public Table? Load() => Run(loader) is { Type: DataType.Table } value ? value.Table : null;
    public Table? Actor(string text) => Run(Compile(text)) is { Type: DataType.Table } value ? value.Table : null;
    public Table NewTable() => new(vm);
    public Table Clock => clock;
    public bool FrameBudgetExhausted => remaining <= 0 || allocated > 32 << 20;
    public void BeginFrame()
    {
        remaining = 48000;
        allocated = 0;
    }
    public Table? Bind(Table actor) => Run(setup, DynValue.NewTable(actor)) is { Type: DataType.Table } result
        ? result.Table : null;
    public bool Tick(Table root)
    {
        clock["root"] = root;
        return Run(update, DynValue.NewTable(clock)) != null;
    }

    private DynValue? Compile(string code)
    {
        if (remaining <= 0 || code.Length is 0 or > 32768 || code.Any(c => c < ' ' && !char.IsWhiteSpace(c))
            || code.StartsWith("MoonSharp_dump", StringComparison.OrdinalIgnoreCase)) return null;
        if (chunks.TryGetValue(code, out var chunk)) return chunk;
        if (chunks.Count >= 128) return null;
        int depth = 0;
        // Bound parser recursion before entering the bytecode compiler.
        foreach (char c in code)
        {
            if (c is '{' or '(' or '[') depth++;
            if (c is '}' or ')' or ']') depth--;
            if (Math.Abs(depth) > 48) return null;
        }
        if (Regex.Count(code, @"\b(?:function|then|do|repeat|not)\b|[.^#-]", RegexOptions.NonBacktracking) > 384) return null;
        try
        {
            string source = Regex.Replace(code, @"\bcmd\s*\(([^()\r\n]*(?:\([^()\r\n]*\)[^()\r\n]*)*)\)",
                m => "[==[" + m.Groups[1].Value + "]==]", RegexOptions.NonBacktracking);
            chunk = vm.LoadString(source, env);
        }
        catch (InterpreterException) { chunk = null; }
        return chunks[code] = chunk;
    }

    public DynValue? Run(DynValue? function, DynValue? argument = null)
    {
        if (function?.Type != DataType.Function || remaining <= 0 || allocated > 32 << 20) return null;
        long before = GC.GetAllocatedBytesForCurrentThread();
        try
        {
            // Reuse the interpreter's stack across elements. A fault or overrun
            // discards the entire coroutine, including pending continuations.
            var coroutine = thread ?? vm.CreateCoroutine(runner).Coroutine;
            thread = null;
            coroutine.AutoYieldCounter = 8;
            long limit = GC.GetAllocatedBytesForCurrentThread() + 1_048_576;
            for (int n = 0; n < 3000 && remaining > 0; n++)
            {
                remaining -= 8;
                var result = n == 0 ? coroutine.Resume(function, argument ?? DynValue.Nil) : coroutine.Resume();
                if (GC.GetAllocatedBytesForCurrentThread() > limit) break;
                if (coroutine.State == CoroutineState.Suspended)
                {
                    thread = coroutine;
                    return result;
                }
                if (coroutine.State != CoroutineState.ForceSuspended) break;
            }
        }
        catch (Exception e) when (e is InterpreterException or ArgumentException or InvalidOperationException
            or IndexOutOfRangeException or OverflowException or InvalidCastException) { }
        finally { allocated += GC.GetAllocatedBytesForCurrentThread() - before; }
        return null;
    }
}
