using System.Text.Json;
using Microsoft.ClearScript.V8;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Windows.Mixed;

// Owned by one preview. All V8 access except Interrupt is serialized.
internal sealed class MixedEngine : IDisposable
{
    private readonly V8ScriptEngine engine = new(V8ScriptEngineFlags.EnableTaskPromiseConversion);

    public MixedEngine()
    {
        try
        {
            engine.MaxRuntimeHeapSize = (UIntPtr)(192 * 1024 * 1024);
            engine.Execute(Script("mma.js"));
            engine.Execute(Script("estimate.js"));
            var init = (Task<object>)engine.Invoke("initializeMixed", Bytes("companella.bin"),
                Bytes("minaclac-72.3.wasm"), Bytes("minaclac-74.0.wasm"));
            init.WaitAsync(TimeSpan.FromSeconds(4)).GetAwaiter().GetResult();
        }
        catch { Dispose(); throw; }
    }

    public DanEstimate Run(MixedChart input, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(4));
        using var interrupt = limit.Token.Register(engine.Interrupt);
        string json = (string)engine.Invoke("estimateMixed", input.Text, input.Rate, input.OdFlag, input.Classic);
        limit.Token.ThrowIfCancellationRequested();
        using var result = JsonDocument.Parse(json);
        var values = result.RootElement;
        var parts = values[0].GetString()!.Split("||", 2, StringSplitOptions.TrimEntries);
        string course = TrimSeries(parts[0], input.Keys == 4 ? "Reform " : "Regular ");
        string? ln = parts.Length == 2 ? TrimSeries(parts[1], "LN ") : null;
        return new(input.Keys == 4 ? course : null, ln, input.Keys == 7 ? course : null)
        {
            MixedRoute = values[2].GetString(),
            Numeric = values[1].ValueKind == JsonValueKind.Number ? values[1].GetDouble() : null
        };
    }

    private static string TrimSeries(string label, string series)
    {
        int prefix = label.StartsWith("< ") || label.StartsWith("> ") ? 2 : 0;
        return label.AsSpan(prefix).StartsWith(series, StringComparison.Ordinal)
            ? label.Remove(prefix, series.Length) : label;
    }

    private static Stream Asset(string name) => typeof(MixedEngine).Assembly.GetManifestResourceStream(name)
        ?? throw new InvalidDataException(name);

    private static string Script(string name)
    {
        using var reader = new StreamReader(Asset(name));
        return reader.ReadToEnd();
    }

    private static string Bytes(string name)
    {
        using var stream = Asset(name);
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return Convert.ToBase64String(bytes);
    }

    public void Dispose() => engine.Dispose();
}
