using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.ClearScript;
using Microsoft.ClearScript.V8;
using YokkoNeko.Import.Skins;
using YokkoNeko.Library.Skins;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Windows.Watari;

// One isolated instance per worker request. Only embedded scripts are executed.
public sealed class SkinConverter : ISkinConverter
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public void Convert(SkinInfo info, PreparedSkin skin, SkinLayout layout, IReadOnlyDictionary<string, byte[]> sounds,
        string extension, Action<string, byte[]> write, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var host = new ConversionHost(write, token);
        // Watari normally maps a single cross-game sound set to all three osu! sets.
        // When the source already has named osu! samples, preserve each one verbatim.
        bool preserveBank = extension == ".osk" && skin.Mania != null;
        var input = new SkinProjection(skin, layout, host).Build(info, preserveBank ? null : sounds);
        Run(host, "exportSkin", JsonSerializer.Serialize(input, Json), extension, token);
        if (preserveBank)
            foreach (var (name, data) in sounds) write(name, data);
    }

    public IReadOnlyDictionary<string, byte[]> ReadMalody(SkinSource source, string root, CancellationToken token)
    {
        var entries = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        long left = 144L << 20;
        void Collect(string name, byte[] data)
        {
            if (entries.Count >= 4096 || (left -= data.Length) < 0)
                throw new InvalidDataException("issue.skin.resource_size");
            entries.Add(name, data);
        }

        string[] paths = source.IndexedNames.Where(key => key.StartsWith(root, StringComparison.OrdinalIgnoreCase)).ToArray();
        using var host = new ConversionHost(Collect, token, (i, limit) => source.ReadEntry(paths[i], limit));
        Run(host, "importMalody", JsonSerializer.Serialize(paths.Select(path => path[root.Length..])), "", token);
        if (!entries.ContainsKey("skin.ini")) throw new InvalidDataException("issue.skin.notes");
        return entries;
    }

    private static void Run(ConversionHost host, string function, string input, string target, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var engine = new V8ScriptEngine(V8ScriptEngineFlags.EnableTaskPromiseConversion)
        {
            MaxRuntimeHeapSize = (UIntPtr)(128 << 20),
            AccessContext = typeof(ConversionHost)
        };
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(15));
        using var interrupt = limit.Token.Register(engine.Interrupt);
        try
        {
            engine.AddHostObject("host", host);
            foreach (string script in new[] { "buffers.js", "skins.js", "convert.js" })
            {
                using var resource = typeof(SkinConverter).Assembly.GetManifestResourceStream(script)
                    ?? throw new InvalidDataException(script);
                using var reader = new StreamReader(resource);
                engine.Execute(script, reader.ReadToEnd());
            }
            var result = (Task<object>)engine.Invoke(function, input, target);
            result.WaitAsync(limit.Token).GetAwaiter().GetResult();
            limit.Token.ThrowIfCancellationRequested();
        }
        catch (Exception) when (limit.IsCancellationRequested)
        {
            token.ThrowIfCancellationRequested();
            throw new TimeoutException("issue.system.timeout");
        }
        catch (ScriptEngineException error)
        {
            if (error.InnerException is IOException or InvalidDataException or UnauthorizedAccessException)
                throw new InvalidDataException(Runtime.FailureReason.Describe(error.InnerException), error);
            throw new InvalidDataException(function == "importMalody" ? "issue.skin.malody" : "issue.skin.convert", error);
        }
    }
}
