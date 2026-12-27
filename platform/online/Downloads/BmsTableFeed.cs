namespace YokkoNeko.Online.Downloads;

// Only fetch table metadata. Neither an imported header nor a song row supplies a network destination.
public sealed class BmsTableFeed : IDisposable
{
    private readonly ChartHttp http = new(null);

    public async Task<(byte[] Header, byte[] Data)> Read(int source, CancellationToken token)
    {
        var (root, header, data) = source switch
        {
            1 => ("https://miraiscarlet.github.io/bms/table/genocide_insane/", "header_insane.json", "data_insane.json"),
            2 => ("https://rattoto10.github.io/second_table/", "insane_header.json", "insane_data.json"),
            _ => throw new ArgumentOutOfRangeException(nameof(source), "issue.table.source")
        };
        var title = Fetch(root + header, token);
        var entries = Fetch(root + data, token);
        await Task.WhenAll(title, entries).ConfigureAwait(false);
        return (title.Result, entries.Result);
    }

    private async Task<byte[]> Fetch(string url, CancellationToken token)
    {
        using var bytes = new MemoryStream();
        await http.ReadAsync(new Uri(url), bytes, null, token, 8 << 20).ConfigureAwait(false);
        return bytes.ToArray();
    }

    public void Dispose() => http.Dispose();
}
