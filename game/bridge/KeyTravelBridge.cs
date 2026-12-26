using System;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

public partial class KeyTravelBridge : Node
{
    [Signal] public delegate void ConfigurationEventHandler(bool master, bool continuous,
        int[] actuation, int[] press, int[] release);
    [Signal] public delegate void MotionEventHandler(int depth, int peak);
    [Signal] public delegate void UnavailableEventHandler();

    internal Func<int[], int, IKeyTravelMonitor>? Open { get; set; }
    private IKeyTravelMonitor? monitor;
    private KeyTravelSettings? previous;
    private KeyTravelSample last = new(-1, -1);

    public override void _Ready() => Stop();

    public void Begin(int[] keys, int selected)
    {
        Stop();
        monitor = Open?.Invoke(keys, selected);
        SetProcess(true);
    }

    public void Stop()
    {
        SetProcess(false);
        monitor?.Dispose();
        monitor = null;
        previous = null;
        last = new(-1, -1);
    }

    public override void _Process(double delta)
    {
        if (monitor is not { Failed: false } active)
        {
            Stop();
            EmitSignal(SignalName.Unavailable);
            return;
        }
        if (active.Settings is { } config && !ReferenceEquals(config, previous))
        {
            previous = config;
            int count = config.Keys.Count;
            int[] ap = new int[count], down = new int[count], up = new int[count];
            for (int i = 0; i < count; i++)
                (ap[i], down[i], up[i]) = config.Keys[i];
            EmitSignal(SignalName.Configuration, config.Master, config.Continuous, ap, down, up);
        }
        var reading = active.Sample;
        if (reading == last) return;
        last = reading;
        EmitSignal(SignalName.Motion, reading.Depth, reading.Peak);
    }

    public override void _ExitTree() => Stop();
}
