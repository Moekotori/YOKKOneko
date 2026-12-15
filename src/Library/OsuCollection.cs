using System.Text;
using Realms;

namespace YokkoNeko.Library;

public sealed record OsuCollection(string Name, IReadOnlyList<IndexedChart> Charts, IReadOnlyList<string> MissingMd5);

internal sealed class CollectionIndex
{
    private readonly List<(string Name, List<string> Hashes)> entries = [];

    public void ReadLazer(Realm db, CancellationToken token)
    {
        if (!db.Schema.TryFindObjectSchema("BeatmapCollection", out _)) return;
        foreach (var item in db.DynamicApi.All("BeatmapCollection"))
        {
            token.ThrowIfCancellationRequested();
            var hashes = new List<string>();
            foreach (var checksum in item.DynamicApi.GetList<string>("BeatmapMD5Hashes"))
            {
                token.ThrowIfCancellationRequested();
                hashes.Add(checksum);
            }
            entries.Add((item.DynamicApi.Get<string>("Name"), hashes));
        }
    }

    public void ReadStable(string path, CancellationToken token)
    {
        if (!File.Exists(path)) return;
        using var input = new BinaryReader(File.OpenRead(path), Encoding.UTF8);
        input.ReadInt32(); // stable build
        int count = input.ReadInt32();
        if (count is < 0 or > 100_000) throw new InvalidDataException("Invalid collection count.");
        int remaining = 2_000_000;
        for (int i = 0; i < count; i++)
        {
            token.ThrowIfCancellationRequested();
            string name = ReadString(input, 65536);
            int length = input.ReadInt32();
            if (length < 0 || length > remaining) throw new InvalidDataException("Invalid collection size.");
            remaining -= length;
            var hashes = new List<string>();
            for (int j = 0; j < length; j++)
            {
                token.ThrowIfCancellationRequested();
                hashes.Add(ReadString(input, 32));
            }
            entries.Add((name, hashes));
        }
    }

    internal static string ReadString(BinaryReader input, int maxSize)
    {
        byte flag = input.ReadByte();
        if (flag == 0) return "";
        if (flag != 11) throw new InvalidDataException("Invalid osu! string.");
        int length = input.Read7BitEncodedInt();
        if (length < 0 || length > maxSize) throw new InvalidDataException("Invalid osu! string length.");
        Span<byte> buffer = length <= 128 ? stackalloc byte[length] : new byte[length];
        input.BaseStream.ReadExactly(buffer);
        return Encoding.UTF8.GetString(buffer);
    }

    public IReadOnlyList<OsuCollection> Bind(List<IndexedChart> charts, CancellationToken token)
    {
        if (entries.Count == 0) return [];
        var byHash = new Dictionary<string, IndexedChart>(StringComparer.OrdinalIgnoreCase);
        foreach (var chart in charts)
        {
            if (chart.OsuMd5 is not { Length: 32 } hash) continue;
            if (chart.Source == ChartSource.Osz) byHash.TryAdd(hash, chart);
            else byHash[hash] = chart;
        }
        var result = new List<OsuCollection>(entries.Count);
        foreach (var (name, hashes) in entries)
        {
            var matched = new List<IndexedChart>();
            var missing = new List<string>();
            foreach (var hash in hashes)
            {
                token.ThrowIfCancellationRequested();
                if (byHash.TryGetValue(hash, out var chart)) matched.Add(chart);
                else missing.Add(hash);
            }
            result.Add(new(name, matched.AsReadOnly(), missing.AsReadOnly()));
        }
        return result.AsReadOnly();
    }
}
