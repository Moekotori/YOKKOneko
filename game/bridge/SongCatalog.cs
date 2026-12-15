#if GODOT_WINDOWS
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Library;

namespace YokkoNeko.Bridge;

public partial class SongCatalog : Node
{
    [Signal] public delegate void ScannedEventHandler(string message);
    private CancellationTokenSource? scan;
    private IndexedChart[] all = [], matches = [];
    internal IndexedChart Selected(int row) => matches[row];

    public async void Scan(string path)
    {
        scan?.Cancel();
        using var request = new CancellationTokenSource();
        scan = request;
        string message;
        try
        {
            var result = await ChartScanner.ScanAsync(path, cancellationToken: request.Token);
            var songs = await Task.Run(() => result.Sets.SelectMany(s => s.Difficulties)
                .Where(PlayFiles.Supported).ToArray(), request.Token);
            if (request.IsCancellationRequested) return;
            all = songs;
            message = songs.Length == 0 ? Tr("select.no_supported") : "";
            if (!result.IsComplete || result.Issues.Count > 0)
            {
                var reason = result.Issues.FirstOrDefault()?.Reason ?? message;
                message = Tr("select.incomplete") + (reason.Length == 0 ? "" : $"  ·  {reason}");
            }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex) { message = ex.Message; }
        if (request.IsCancellationRequested) return;
        scan = null;
        EmitSignal(SignalName.Scanned, message);
    }

    public int Filter(string search, int keys)
    {
        search = search.Trim();
        bool Has(string? s) => s?.Contains(search, StringComparison.OrdinalIgnoreCase) == true;
        matches = all.Where(c =>
        {
            var m = c.Metadata;
            return (keys == 0 || keys == m.Keys) && (search.Length == 0 ||
                Has(m.Title) || Has(m.TitleUnicode) || Has(m.Artist) || Has(m.ArtistUnicode) ||
                Has(m.Difficulty) || Has(m.Creator));
        }).ToArray();
        return matches.Length;
    }

    public Godot.Collections.Dictionary Row(int index)
    {
        var m = Selected(index).Metadata;
        return new()
        {
            ["title"] = string.IsNullOrWhiteSpace(m.TitleUnicode) ? m.Title : m.TitleUnicode,
            ["artist"] = string.IsNullOrWhiteSpace(m.ArtistUnicode) ? m.Artist : m.ArtistUnicode,
            ["version"] = m.Difficulty, ["creator"] = m.Creator, ["keys"] = m.Keys!.Value,
            ["bpm"] = (int)Math.Round(m.CommonBpm ?? m.InitialBpm ?? 0), ["count"] = m.NoteCount ?? 0
        };
    }

    public override void _ExitTree() => scan?.Cancel();
}
#endif
