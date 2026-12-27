using System.Numerics;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Storyboards;

public readonly record struct StoryDraw(StoryLayer Layer, int Image, Vector2 Origin, StoryPose Pose);

// One cursor per play session. Only trigger history is stateful. All transforms
// and animation frames are evaluated directly at the supplied chart time.
public sealed class StoryboardPlayer
{
    public Storyboard Board { get; }
    private readonly int[] visible;
    private readonly StoryDraw[] draws;
    private readonly StoryTriggers triggers;
    private readonly BgaCue[] bga;
    public double LastMiss => triggers.LastMiss;
    public int DroppedSignals => triggers.DroppedSignals;
    public bool HasTriggers => Board.TriggerCount > 0;
    public bool HasSignals => triggers.HasSignals;

    public StoryboardPlayer(Storyboard board)
    {
        Board = board;
        visible = new int[board.Sprites.Length];
        bga = board.Bga == null ? [] : new BgaCue[BgaTimeline.PlaneCount];
        draws = new StoryDraw[Math.Min(8192, Math.Max(visible.Length, bga.Length))];
        triggers = new(board);
    }

    public void Reset() => triggers.Reset();
    public void Hit(double at, in HitSample hit, in TimingChange point) => triggers.Hit(at, hit, point);
    public void Miss(double at) => triggers.Miss(at);
    public void Key(in PlayInput input) => triggers.Key(input);
    public void SetPassing(double at, bool value) => triggers.SetPassing(at, value);
    public void Publish() => triggers.Publish();

    // A hidden canvas still consumes the frame handed off by the input writer.
    public void AdvancePublished(double ms) => triggers.Advance(ms);

    // While the renderer is stopped, drain historical triggers in bounded batches.
    public void AdvanceTo(double ms)
    {
        triggers.Publish();
        triggers.Advance(ms);
    }

    public ReadOnlySpan<StoryDraw> Frame(double ms)
    {
        Publish();
        return DrawPublished(ms);
    }

    public ReadOnlySpan<BgaCue> DrawBga(double ms)
    {
        triggers.Advance(ms);
        return bga.AsSpan(0, Board.Bga?.Select(ms, LastMiss, triggers.Keys?.Frame(ms), bga) ?? 0);
    }

    public ReadOnlySpan<StoryDraw> DrawPublished(double ms)
    {
        if (Board.Bga is { } timeline)
        {
            // Image-only callers use the same selection as the mixed-media stage.
            var layers = DrawBga(ms);
            if (!timeline.OverlayPoor && !layers.IsEmpty && layers[^1].Plane == BgaPlane.Poor)
                layers = layers[^1..];
            int images = 0;
            foreach (ref readonly var cue in layers)
                if (cue.Image >= 0 && cue.Opacity != 0)
                    draws[images++] = new(cue.Plane == BgaPlane.Base ? StoryLayer.Background : StoryLayer.Foreground,
                        cue.Image, new(.5f, .5f), new StoryPose(new(320, 240)) { Alpha = cue.Opacity / 255f });
            return draws.AsSpan(0, images);
        }
        triggers.Advance(ms);
        int count = Board.Lifetimes.Find(ms, visible);
        // A trigger with no explicit window can span the whole map. Only
        // include its sprite after a matching event, until the effect expires.
        var effects = triggers.ActiveSprites;
        effects.CopyTo(visible.AsSpan(count));
        count += effects.Length;
        visible.AsSpan(0, count).Sort();
        int written = 0;
        Span<double> stamps = stackalloc double[(int)StoryProperty.FlipY + 1];
        for (int i = 0; i < count && written < draws.Length; i++)
        {
            int index = visible[i];
            var sprite = Board.Sprites[index];
            if (!sprite.TriggerOnly && (ms >= sprite.End || !Storyboard.LayerEnabled(sprite.Layer, triggers.Passing))) continue;
            stamps.Fill(double.PositiveInfinity);
            var pose = new StoryPose(sprite.Position);
            sprite.Commands?.Apply(ms, ref pose, stamps);
            double start = sprite.Commands?.Start ?? double.NegativeInfinity;
            if (sprite.Triggers.Length > 0)
                triggers.Apply(index, ms, sprite.TriggerOnly, ref start, ref pose, stamps);
            if (double.IsNegativeInfinity(start) || pose.Alpha <= 0 ||
                sprite.TriggerOnly && !Storyboard.LayerEnabled(sprite.Layer, triggers.Passing)) continue;
            pose.Finish();
            if (pose.Scale.X == 0 || pose.Scale.Y == 0) continue;
            draws[written++] = new(sprite.Layer, sprite.FrameAt(ms - start), sprite.Origin, pose);
        }
        triggers.Prune();
        return draws.AsSpan(0, written);
    }

    // Evaluate the selected clip after DrawPublished has drained this frame's
    // signals. Video commands use chart time, decoding uses clip-local time.
    public StoryPose VideoPose(in StoryVideo clip, double ms, double durationMs = double.PositiveInfinity)
    {
        Span<double> stamps = stackalloc double[(int)StoryProperty.FlipY + 1];
        stamps.Fill(double.PositiveInfinity);
        var pose = new StoryPose(clip.Offset);
        clip.Commands?.Apply(ms, ref pose, stamps);
        double start = clip.StartMs;
        if (clip.Triggers.Length != 0)
            triggers.Apply(clip.Target, ms, false, ref start, ref pose, stamps);
        // Respect explicit fades, triggered opacity and authored multi-clip
        // cuts. Plain single osu! videos have a half-second fade at each end.
        if (!Board.FitToStage && Board.Videos.Length == 1 && double.IsPositiveInfinity(stamps[(int)StoryProperty.Alpha]))
        {
            double elapsed = ms - clip.StartMs;
            double fade = Math.Min(500, durationMs * .5);
            if (fade > 0) pose.Alpha = (float)Math.Clamp(Math.Min(elapsed, durationMs - elapsed) / fade, 0, 1);
        }
        pose.Finish();
        return pose;
    }
}
