using System.Text.Json.Serialization;

namespace YokkoNeko.Core.Skins;

// Each frame indexes the installed skin's private asset table. A Quaver snap can
// select a file or an atlas cell. Etterna can animate columns within a beat row.
public sealed record Sprite(int[] Frames, float Fps = 0, int Columns = 1, int Rows = 1,
    float Rotation = 0, bool Flip = false, bool BeatColors = false, bool HiDpi = false)
{
    public AtlasAnimation? Animation { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ActorTrack[]? Commands { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Sprite[]? Layers { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Model { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ScriptSlot { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Quad { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? EffectDuration { get; init; }

    public IEnumerable<int> Images() => Layers == null ? Frames : Layers.SelectMany(s => s.Images());
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Snap { get; init; }

    public int ImageAt(double seconds, int beat, bool loop) => Frames[Snap
        ? Math.Clamp(beat, 0, Frames.Length - 1) : Frame(seconds, Frames.Length, loop)];

    public int CellAt(double seconds, int beat, bool loop, int? cell = null)
    {
        int count = Columns * Rows;
        if (count == 1) return 0;
        if (Snap) return BeatColors ? Math.Clamp(beat, 0, count - 1) : 0;
        int? animated = Animation?.Cell(seconds, loop);
        if (BeatColors)
        {
            if (Rows == 1) return Math.Clamp(beat, 0, Columns - 1);
            int column = animated ?? Frame(seconds, Columns, true);
            return Math.Clamp(beat, 0, Rows - 1) * Columns + column % Columns;
        }
        return Math.Clamp(animated ?? cell ?? Frame(seconds, count, loop), 0, count - 1);
    }

    private int Frame(double seconds, int count, bool loop)
    {
        if (count == 1) return 0;
        double elapsed = Math.Max(0, seconds) * (Fps > 0 ? Fps : 8);
        return (int)(loop ? elapsed % count : Math.Min(elapsed, count - 1));
    }
}
