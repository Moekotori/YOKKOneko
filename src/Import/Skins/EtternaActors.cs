using System.Globalization;
using MoonSharp.Interpreter;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

// Resolve actor trees once per button/element, keeping parent transforms separate from children.
internal sealed class EtternaActors
{
    private readonly NoteSkinLua lua;
    private readonly ActorCommands commands;
    private readonly EtternaResources files;
    private readonly EtternaModels models;
    private readonly ActorBindings bindings;
    private string button = "", element = "";
    private int lane;
    public ScriptedActors? Scripts => bindings.Snapshot();
    public void BeginMode() => bindings.Clear();
    private int nodes;
    public SkinModel[]? Models => models.Snapshot();

    public EtternaActors(SkinSource source, EtternaLayers layers, EtternaResources files)
    {
        this.files = files;
        models = new(source, layers, files.Texture);
        bindings = new(layers);
        lua = new(layers);
        commands = new(lua);
    }

    public Sprite? Load(string button, string element, int lane)
    {
        nodes = 0;
        var casing = CultureInfo.InvariantCulture.TextInfo;
        this.button = casing.ToTitleCase(button);
        this.element = casing.ToTitleCase(element).Replace("Bottomcap", "BottomCap").Replace("Topcap", "TopCap");
        this.lane = lane;
        lua.Context(this.button, this.element);
        return Root(lua.Load(), null, 0);
    }

    public Sprite? Element(string name, int depth = 0)
    {
        if (depth > 6 || nodes > 40) return null;
        if (files.Code(name) is { } text && Root(lua.Actor(text), text, depth + 1) is { } actor) return actor;
        return files.Find(name);
    }

    private Sprite? Root(Table? actor, string? code, int depth)
    {
        if (actor == null) return null;
        var targets = bindings.NeedsUpdates(code) ? new List<int[]>() : null;
        var sprite = Read(actor, depth, targets, []);
        if (sprite == null || targets == null) return sprite;
        return bindings.Attach(sprite, code, button, element, lane, targets);
    }

    private Sprite? Read(Table? actor, int depth, List<int[]>? targets, int[] indices)
    {
        if (actor == null || depth > 7 || ++nodes > 40) return null;
        Sprite? result = null;
        if (actor.Get("Quad").Boolean)
            result = new Sprite([]) { Quad = true };
        else if (actor.Get("Meshes").String is { } mesh)
            result = models.Load(mesh, actor.Get("Materials").String, actor.Get("Bones").String);
        else if (actor.Get("Texture").String is { } path && path.Length <= 768)
        {
            string name = Path.GetFileNameWithoutExtension(path.Trim().Replace('\\', '/'));
            result = actor.Get("LoadElement").Boolean ? null : files.Texture(name);
            result ??= Element(name, depth);
            if (result != null && ActorCommands.Frames(actor, result.Columns * result.Rows) is { } animation)
                result = result with { Animation = animation };
        }
        else
        {
            List<Sprite> layers = [];
            for (int i = 1; i <= 32 && nodes < 40; i++)
            {
                var child = actor.Get(i);
                if (child.IsNil()) break;
                if (child.Type == DataType.Table && Read(child.Table, depth + 1, targets,
                    targets == null ? [] : [.. indices, i]) is { } part) layers.Add(part);
            }
            if (layers.Count > 0) result = new Sprite([]) { Layers = layers.ToArray() };
        }
        if (result == null) return null;
        if (commands.Read(actor) is { } tracks)
            result = result.Commands == null ? result with { Commands = tracks } :
                new Sprite([]) { Layers = [result], Commands = tracks };
        if (targets != null)
        {
            targets.Add(indices);
            if (result.ScriptSlot != null) result = new Sprite([]) { Layers = [result] };
            result = result with { ScriptSlot = -targets.Count };
        }
        return result;
    }
}
