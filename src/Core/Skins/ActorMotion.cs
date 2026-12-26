using System.Numerics;

namespace YokkoNeko.Core.Skins;

public enum ActorEvent { Init, Press, Lift, W1, W2, W3, W4, W5, Miss, Holding }
public sealed record ActorTrack(ActorEvent Trigger, ActorOp[] Ops);
public readonly record struct ActorOp(string Key, float X = 0, float Y = 0, float Z = 0, float W = 1);

// A seekable presentation sample. Timelines are recorded at import, never run Lua on the play thread.
public struct ActorPose
{
    public Vector2 Offset, Scale;
    public Vector3 Rotation;
    public Vector4 Tint;
    public int? State;
    public static ActorPose Identity => new() { Scale = Vector2.One, Tint = Vector4.One };

    public static ActorPose Sample(ActorTrack[] tracks, double seconds, double beats, ActorEvent trigger, double age)
    {
        var pose = Identity;
        bool lifting = false;
        if (trigger == ActorEvent.Lift)
            foreach (var track in tracks)
                if (track.Trigger == ActorEvent.Lift) { lifting = true; break; }
        foreach (var track in tracks)
        {
            if (track.Trigger == ActorEvent.Init) pose.Apply(track.Ops, seconds, beats, seconds);
            else if (track.Trigger == ActorEvent.Press && lifting)
                pose.Apply(track.Ops, seconds, beats, 600);
            else if (track.Trigger == trigger) pose.Apply(track.Ops, seconds, beats, age);
        }
        return pose;
    }

    private void Apply(ActorOp[] ops, double seconds, double beats, double elapsed)
    {
        string effect = "", ease = "";
        Vector3 magnitude = new(0, 0, 180);
        Vector4 first = Vector4.One, second = new(1, 1, 1, 0);
        float period = 1, offset = 0, factor = 1;
        Vector4 timing = default;
        double clock = seconds, cursor = 0;
        ActorPose start = this;
        foreach (var op in ops)
        {
            float x = op.X;
            switch (op.Key)
            {
                case "repeat":
                    if (elapsed > x && op.Y > 0) elapsed = x + (elapsed - x) % op.Y;
                    break;
                case "linear": case "accelerate": case "decelerate": case "sleep":
                    if (elapsed < cursor) goto Animate;
                    start = this;
                    ease = op.Key;
                    factor = x <= 0 ? 1 : Math.Clamp((float)((elapsed - cursor) / x), 0, 1);
                    cursor += Math.Max(0, x);
                    if (ease == "sleep" && elapsed < cursor) goto Animate;
                    if (ease == "accelerate") factor *= factor;
                    if (ease == "decelerate") factor *= 2 - factor;
                    break;
                case "x": Offset.X = float.Lerp(start.Offset.X, x, factor); break;
                case "y": Offset.Y = float.Lerp(start.Offset.Y, x, factor); break;
                case "xy": Offset = Vector2.Lerp(start.Offset, new(x, op.Y), factor); break;
                case "addx": Offset.X += factor * x; break;
                case "addy": Offset.Y += factor * x; break;
                case "zoom": Scale = Vector2.Lerp(start.Scale, new(x), factor); break;
                case "zoomto": Scale = Vector2.Lerp(start.Scale, new(x / 64, op.Y / 64), factor); break;
                case "zoomtowidth": Scale.X = float.Lerp(start.Scale.X, x / 64, factor); break;
                case "zoomtoheight": Scale.Y = float.Lerp(start.Scale.Y, x / 64, factor); break;
                case "zoomx": Scale.X = float.Lerp(start.Scale.X, x, factor); break;
                case "zoomy": Scale.Y = float.Lerp(start.Scale.Y, x, factor); break;
                case "rotationx": Rotation.X = float.Lerp(start.Rotation.X, x, factor); break;
                case "rotationy": Rotation.Y = float.Lerp(start.Rotation.Y, x, factor); break;
                case "rotationz": Rotation.Z = float.Lerp(start.Rotation.Z, x, factor); break;
                case "diffuse": Tint = Vector4.Lerp(start.Tint, new(x, op.Y, op.Z, op.W), factor); break;
                case "diffusealpha": Tint.W = float.Lerp(start.Tint.W, x, factor); break;
                case "visible": Tint.W = x == 0 ? 0 : 1; break;
                case "setstate": State = (int)x; break;
                case "pause": State ??= 0; break;
                case "animate": State = x == 0 ? State ?? 0 : null; break;
                case "effectclock": clock = x == 1 ? beats : seconds; break;
                case "effectperiod": period = Math.Max(.001f, x); break;
                case "effecttiming":
                    timing = new(x, op.Y, op.Z, op.W);
                    period = Math.Max(.001f, x + op.Y + op.Z + op.W);
                    break;
                case "effectoffset": offset = x; break;
                case "effectmagnitude": magnitude = new(x, op.Y, op.Z); break;
                case "effectcolor1": first = new(x, op.Y, op.Z, op.W); break;
                case "effectcolor2": second = new(x, op.Y, op.Z, op.W); break;
                case "spin": case "pulse": case "bob": case "bounce": case "wag": case "diffuseshift":
                case "diffuseblink": case "diffuseramp": case "glowshift": case "stopeffect":
                    effect = op.Key;
                    if (effect == "pulse") magnitude = new(1, 1.2f, 0);
                    break;
            }
        }
    Animate:
        if (effect == "") return;
        double cycles = (clock + offset) / period;
        float phase = (float)(cycles - Math.Floor(cycles));
        float wave = MathF.Sin(phase * MathF.Tau);
        float mix = .5f - .5f * MathF.Cos(phase * MathF.Tau);
        if (timing != default)
        {
            float t = phase * period;
            phase = t < timing.X ? t / timing.X : t < timing.X + timing.Y ? 1 :
                Math.Clamp(1 - (t - timing.X - timing.Y) / Math.Max(.001f, timing.Z), 0, 1);
            mix = .5f - .5f * MathF.Cos(phase * MathF.PI);
        }
        switch (effect)
        {
            case "spin": Rotation += magnitude * (float)clock; break;
            case "wag": Rotation += magnitude * wave; break;
            case "pulse": Scale *= float.Lerp(magnitude.X, magnitude.Y, mix); break;
            case "bob": case "bounce":
                Offset += new Vector2(magnitude.X, magnitude.Y) * (effect == "bob" ? wave : Math.Abs(wave));
                break;
            case "diffuseblink": Tint *= phase < .5f ? first : second; break;
            case "diffuseramp": Tint *= Vector4.Lerp(first, second, phase); break;
            case "glowshift": case "diffuseshift": Tint *= Vector4.Lerp(first, second, mix); break;
        }
    }
}
