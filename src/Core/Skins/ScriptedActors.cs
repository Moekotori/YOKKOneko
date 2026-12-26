namespace YokkoNeko.Core.Skins;

// Only actors requiring live callbacks have bindings. Paths are child indices in the Lua actor table.
public sealed record ScriptedActors(string[] Loaders, Dictionary<string, string> Metrics, ActorScript[] Programs, int Slots);
public sealed record ActorScript(string? Source, string Button, string Element, int Lane, int FirstSlot, int[][] Paths);

public readonly record struct ActorClock(double Seconds, double Beats, double Bpm, int Down, int Holding,
    ulong Hits, int Combo)
{
    // Each lane contains a rolling hit number and grade. Repeated draws of a hit do not retrigger Lua.
    public byte Hit(int lane) => (byte)(Hits >> (8 * lane));
}

public readonly record struct ActorOverride(float? X, float? Y, float? ZoomX, float? ZoomY,
    float? RotationX, float? RotationY, float? RotationZ, float? Red, float? Green, float? Blue,
    float? Alpha, int? State)
{
    public void Apply(ref ActorPose pose)
    {
        pose.Offset = new(X ?? pose.Offset.X, Y ?? pose.Offset.Y);
        pose.Scale = new(ZoomX ?? pose.Scale.X, ZoomY ?? pose.Scale.Y);
        pose.Rotation = new(RotationX ?? pose.Rotation.X, RotationY ?? pose.Rotation.Y, RotationZ ?? pose.Rotation.Z);
        pose.Tint = new(Red ?? pose.Tint.X, Green ?? pose.Tint.Y, Blue ?? pose.Tint.Z, Alpha ?? pose.Tint.W);
        pose.State = State ?? pose.State;
    }
}
