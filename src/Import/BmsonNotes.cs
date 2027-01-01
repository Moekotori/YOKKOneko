using System.Text.Json;
using YokkoNeko.Core.Play;
using static YokkoNeko.Import.BmsonData;

namespace YokkoNeko.Import;

// Merge sound channels on (x,y) before counting heads. A channel's simultaneous
// notes share a slice, independently of layers contributed by other channels.
internal sealed class BmsonNotes(int keys, bool popn, BmsonTiming clock, ChartBody? body, CancellationToken token)
{
    private readonly record struct Cell(int X, int Y, int Length, bool Continue, bool Up);
    private readonly record struct Head(int Length, int Layer, byte Damage = 0);
    private readonly Dictionary<(int X, int Y), Head> heads = [];
    private readonly List<(int X, int Y, int Layer)> hidden = [];
    private int events;
    public int Scratches { get; private set; }
    public int ScratchHolds { get; private set; }
    public bool HasScratch { get; private set; }
    public bool HasAudio { get; private set; }
    public long Last { get; private set; }
    public int Count => heads.Count;
    public int Holds { get; private set; }
    private bool Disc(int x) => !popn && x is 8 or 16;

    // BEAT 5K/10K use the same eight slots per deck as 7K/14K, leaving 6 and 7 empty.
    private int Column(JsonElement note)
    {
        token.ThrowIfCancellationRequested();
        if (++events > 250_000) throw new InvalidDataException("issue.bmson.objects");
        int x = Pulse(note, "x");
        if (popn) return x <= keys ? x : 0;
        int width = keys >= 10 ? keys / 2 : keys;
        if (x < 1 || x > (keys >= 10 ? 16 : 8)) return 0;
        if (x % 8 == 0) HasScratch = true;
        return x % 8 > width ? 0 : x;
    }

    private int Lane(BmsLayout layout, int x) => popn ? layout.FirstKey + x - 1 : Disc(x)
        ? x == 8 ? 0 : layout.Lanes - 1
        : layout.FirstKey + (x - 1) / 8 * layout.Width + (x - 1) % 8;

    public void Read(JsonElement root)
    {
        foreach (var channel in Items(root, "sound_channels", "soundChannel"))
            Sound(channel);
        foreach (var channel in Items(root, "mine_channels"))
        {
            string? path = Text(channel, "name");
            foreach (var item in Items(channel, "notes"))
            {
                int x = Column(item);
                if (x == 0) continue;
                int damage = (int)Math.Clamp(Math.Round(Value(item, "damage", 1) * 2), 1, 200);
                heads.TryAdd((x, Pulse(item)), new(0, 0, (byte)damage));
                HasAudio |= path != null;
                if (body is { MineLayer: 0 }) body.MineLayer = body.Layer(path, 100);
            }
        }
        foreach (var channel in Items(root, "key_channels"))
        {
            string? path = Text(channel, "name");
            int layer = body?.Layer(path, 100) ?? 0;
            foreach (var item in Items(channel, "notes"))
            {
                int x = Column(item);
                if (x == 0) continue;
                HasAudio |= path != null;
                if (body != null) hidden.Add((x, Pulse(item), layer));
            }
        }
        if (heads.Count == 0) throw new InvalidDataException("issue.bmson.empty");
        foreach (var ((x, y), head) in heads)
        {
            Last = Math.Max(Last, (long)y + head.Length);
            if (head.Length > 0) Holds++;
            if (!Disc(x)) continue;
            Scratches++;
            if (head.Length > 0) ScratchHolds++;
        }
        var layout = BmsLayout.Resolve(keys, HasScratch, body?.AutoScratch == true, Count, Scratches);
        if (body != null) Build(layout);
    }

    private void Sound(JsonElement channel)
    {
        string? path = Text(channel, "name");
        var cells = new List<Cell>();
        foreach (var item in Items(channel, "notes"))
        {
            int x = Column(item);
            cells.Add(new(x, Pulse(item), Pulse(item, "l"), Flag(item, "c"), Flag(item, "up")));
            int type = Pulse(item, "t");
            if (body != null && body.HoldMode == BmsHoldMode.Normal && type is 2 or 3)
                body.HoldMode = type == 2 ? BmsHoldMode.Charge : BmsHoldMode.HellCharge;
        }
        HasAudio |= path != null && cells.Count != 0;
        cells.Sort(static (a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
        double origin = 0;
        for (int i = 0; i < cells.Count;)
        {
            token.ThrowIfCancellationRequested();
            int y = cells[i].Y, end = i;
            bool restart = i == 0, playable = false, keyboard = false;
            while (end < cells.Count && cells[end].Y == y)
            {
                var cell = cells[end++];
                restart |= !cell.Continue;
                playable |= cell.X > 0 && !cell.Up;
                keyboard |= cell.X > 0 && !Disc(cell.X) && !cell.Up;
            }
            double at = clock.Time(y);
            if (restart) origin = at;
            int slice = body != null && path != null && cells.Count > 1
                ? body.Slice(path, at - origin, end == cells.Count ? double.PositiveInfinity : clock.Time(cells[end].Y) - origin)
                : 0;
            if (!playable && body != null) body.CueLayer(at, body.Layer(path, 100, slice: slice));
            for (int j = i; j < end; j++)
            {
                var cell = cells[j];
                if (cell.X == 0 || cell.Up) continue;
                var pos = (cell.X, y);
                var old = heads.GetValueOrDefault(pos);
                bool duplicate = j > i && cells[j - 1].X == cell.X && !cells[j - 1].Up;
                bool autoShared = body?.AutoScratch == true && keyboard && Disc(cell.X);
                int layer = duplicate || autoShared ? old.Layer : body?.Layer(path, 100, old.Layer, slice: slice) ?? 0;
                heads[pos] = new(Math.Max(old.Length, cell.Length), layer);
            }
            i = end;
        }
    }

    private void Build(BmsLayout layout)
    {
        var summary = new NoteSummary(body, layout.Lanes);
        foreach (var ((x, y), head) in heads)
        {
            token.ThrowIfCancellationRequested();
            double start = clock.Time(y);
            if (Disc(x) && layout.Automatic)
            {
                body!.CueLayer(start, head.Layer);
                continue;
            }
            summary.Add(Lane(layout, x), start, clock.Time((long)y + head.Length), NoteSummary.Color(clock.Beat(y)),
                new HitSample { Layer = head.Layer }, head.Damage == 0 ? NoteKind.Normal : NoteKind.Mine,
                mineDamage: head.Damage);
        }
        foreach (var (x, y, layer) in hidden.OrderBy(n => n.Y))
            if (!Disc(x) || !layout.Automatic)
                body!.KeyChanges.Add(new(Lane(layout, x), clock.Time(y), layer));
    }
}
