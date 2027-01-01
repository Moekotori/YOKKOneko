using System.Text.Json;
using System.Text.RegularExpressions;
using MoonSharp.Interpreter;

namespace YokkoNeko.Import.Skins;

// One import-time VM for self-contained data generators. Only plain tables
// cross the boundary. No filesystem, module loader, CLR or per-frame callbacks.
internal static class BeatorajaLua
{
    private static readonly string[] Fields =
        ["type", "name", "author", "w", "h", "source", "image", "note", "bga", "destination"];

    public static JsonDocument Read(string code, CancellationToken token)
    {
        Validate(code);
        try
        {
            var vm = new Script(CoreModules.Basic | CoreModules.Math | CoreModules.TableIterators | CoreModules.Table);
            var env = new Table(vm);
            foreach (string name in new[] { "type", "tostring", "tonumber", "pairs", "ipairs", "math" })
                env.Set(name, vm.Globals.Get(name));
            var table = new Table(vm);
            table.Set("insert", vm.Globals.Get("table").Table.Get("insert"));
            env.Set("table", DynValue.NewTable(table));
            var settings = new Table(vm);
            foreach (string key in new[] { "option", "offset", "filepath" })
                settings.Set(key, DynValue.NewTable(vm));
            env.Set("skin_config", DynValue.NewTable(settings));
            var task = vm.CreateCoroutine(vm.LoadString(code, env)).Coroutine;
            task.AutoYieldCounter = 8;
            long limit = GC.GetAllocatedBytesForCurrentThread() + (12 << 20);
            for (int n = 0; n < 30000; n++)
            {
                if ((n & 255) == 0) token.ThrowIfCancellationRequested();
                var result = task.Resume();
                if (GC.GetAllocatedBytesForCurrentThread() > limit) break;
                if (task.State == CoroutineState.Dead && result.Type == DataType.Table) return Project(result.Table);
                if (task.State != CoroutineState.ForceSuspended) break;
            }
        }
        catch (Exception e) when (e is InterpreterException or ArgumentException or InvalidOperationException
            or IndexOutOfRangeException or OverflowException or InvalidCastException)
        {
            throw new InvalidDataException("issue.skin.index", e);
        }
        throw new InvalidDataException("issue.skin.index");
    }

    private static void Validate(string code)
    {
        if (code.Length is 0 or > 98304 || code.StartsWith("MoonSharp_dump", StringComparison.OrdinalIgnoreCase) ||
            code.Any(c => c < ' ' && !char.IsWhiteSpace(c))) throw new InvalidDataException("issue.skin.index");
        int depth = 0;
        foreach (char c in code)
        {
            if (c is '{' or '(' or '[') depth++;
            if (c is '}' or ')' or ']') depth--;
            if (Math.Abs(depth) > 48) throw new InvalidDataException("issue.skin.index");
        }
        if (Regex.Count(code, @"\b(?:function|then|do|repeat|not)\b|\.\.|[\^#-]", RegexOptions.NonBacktracking) > 384)
            throw new InvalidDataException("issue.skin.index");
    }

    private static JsonDocument Project(Table skin)
    {
        using var memory = new MemoryStream();
        using var writer = new Utf8JsonWriter(memory);
        int count = 0;
        void Write(DynValue value, int depth)
        {
            if (depth > 10 || ++count > 60000 || writer.BytesPending + writer.BytesCommitted > 1 << 20)
                throw new InvalidDataException("issue.skin.index");
            switch (value.Type)
            {
                case DataType.String when value.String.Length <= 1024:
                    writer.WriteStringValue(value.String);
                    break;
                case DataType.Number when double.IsFinite(value.Number):
                    writer.WriteNumberValue(value.Number);
                    break;
                case DataType.Table when !value.Table.Get(1).IsNil():
                    writer.WriteStartArray();
                    for (int i = 1; ; ++i)
                    {
                        var item = value.Table.Get(i);
                        if (item.IsNil()) break;
                        Write(item, depth + 1);
                    }
                    writer.WriteEndArray();
                    break;
                case DataType.Table:
                    writer.WriteStartObject();
                    foreach (var pair in value.Table.Pairs)
                    {
                        if (pair.Key.Type != DataType.String || pair.Key.String.Length > 64) continue;
                        writer.WritePropertyName(pair.Key.String);
                        Write(pair.Value, depth + 1);
                    }
                    writer.WriteEndObject();
                    break;
                default:
                    writer.WriteNullValue();
                    break;
            }
        }
        writer.WriteStartObject();
        foreach (var field in Fields)
        {
            writer.WritePropertyName(field);
            Write(skin.Get(field), 0);
        }
        writer.WriteEndObject();
        writer.Flush();
        return JsonDocument.Parse(memory.GetBuffer().AsMemory(0, (int)memory.Length));
    }
}
