using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;
using YokkoNeko.Gameplay;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.App;

// The last child of the editor/play scene sees bound buttons before GUI actions.
// Only learning and menu actions cross into GDScript. Lane edges stay in C#.
public partial class ControllerInput : Node
{
    [Signal] public delegate void ObservedEventHandler(string token, bool midi, bool down);
    [Signal] public delegate void PortsChangedEventHandler();
    [Signal] public delegate void InterruptedEventHandler();
    [Signal] public delegate void CommandEventHandler(string action);
    private readonly Dictionary<DeviceKey, int> targets = new();
    private readonly HashSet<(string, int)> axes = new();
    private readonly ControllerButtons buttons;
    private readonly ControllerPorts ports;
    private PlayField? field;
    private string[] actions = [];
    private int lanes;
    private bool learning, focused = true, hasMidi;
    private bool receiving;

    public ControllerInput()
    {
        buttons = new(Changed, key => learning || targets.ContainsKey(key));
        ports = new(buttons);
    }

    public override void _Ready()
    {
        ProcessPriority = -100;
        Input.JoyConnectionChanged += OnConnection;
        ports.ScanPads();
        SetProcess(false);
        SetProcessInput(false);
    }

    public override void _ExitTree()
    {
        Input.JoyConnectionChanged -= OnConnection;
        buttons.Reset();
        ports.Dispose();
    }

    public static bool ValidToken(string token, bool midi) =>
        DeviceKey.TryParse(token, out var key) && key.Midi == midi;
    public static string Caption(string token) =>
        DeviceKey.TryParse(token, out var key) ? key.Caption : "–";
    public static int AxisNumber(string token) =>
        DeviceKey.TryParse(token, out var key) && key.Kind is ControlKind.Positive or ControlKind.Negative
            ? key.Number : -1;
    public string Describe(string token) => DeviceKey.TryParse(token, out var key)
        ? $"{ports.Label(key.Port)}   /   {key.Caption}" + (key.Kind == ControlKind.Note ? $"   (#{key.Number})" : "")
        : "";
    public int PadCount() => ports.PadCount;
    public int MidiCount() => ports.MidiCount;
    public int Unavailable() => ports.Unavailable;
    public string Inventory() => ports.Inventory;
    public bool SupportsMidi() => OS.GetName() is "Windows" or "Linux" or "macOS";

    public void Learn(bool enabled)
    {
        if (enabled == learning) return;
        learning = enabled;
        buttons.Reset();
        ports.Listen(enabled ? [] : null);
        receiving = enabled;
        ports.Capture(focused && receiving);
        SetProcess(enabled);
        SetProcessInput(enabled);
        if (enabled) EmitSignal(SignalName.PortsChanged);
    }

    public void Refresh()
    {
        ports.Refresh();
        EmitSignal(SignalName.PortsChanged);
    }

    public void PrepareMidi(string[] tokens)
    {
        hasMidi = tokens.Length > 0;
        ports.Listen(hasMidi ? tokens : null);
    }

    public void Route(PlayField target, string[] hid, string[] midi, string[] commands)
    {
        field = target;
        actions = commands;
        lanes = hid.Length - actions.Length;
        buttons.Reset();
        targets.Clear();
        axes.Clear();
        Bind(hid);
        Bind(midi);
        receiving = hasMidi && Array.Exists(midi, static token => token.Length != 0);
        ports.Capture(focused && receiving);
        SetProcessInput(targets.Count > 0);
        SetProcess(receiving);
    }

    private void Bind(string[] tokens)
    {
        for (int i = 0; i < tokens.Length; i++)
        {
            if (!DeviceKey.TryParse(tokens[i], out var key)) continue;
            targets.TryAdd(key, i);
            if (key.Kind is ControlKind.Positive or ControlKind.Negative) axes.Add((key.Port, key.Number));
        }
    }

    private void OnConnection(long device, bool connected)
    {
        if (connected) ports.ConnectPad((int)device);
        else ports.DisconnectPad((int)device, Stopwatch.GetTimestamp());
        if (learning) EmitSignal(SignalName.PortsChanged);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut || what == NotificationApplicationPaused)
        {
            focused = false;
            ports.Capture(false);
            buttons.Reset();
        }
        else if (what == NotificationApplicationFocusIn || what == NotificationApplicationResumed)
        {
            ports.Capture(receiving);
            focused = true;
        }
    }

    public override void _Process(double delta)
    {
        if (!focused) return;
        long at = Stopwatch.GetTimestamp();
        if (!ports.Drain(at))
        {
            EmitSignal(SignalName.Interrupted);
            Refresh();
        }
        else if (ports.TopologyChanged(at))
        {
            ports.Rescan();
            if (learning) EmitSignal(SignalName.PortsChanged);
        }
    }

    public override void _Input(InputEvent input)
    {
        if (!focused) return;
        long at = Stopwatch.GetTimestamp();
        if (receiving && !learning && !ports.Drain(at)) return;
        switch (input)
        {
            case InputEventJoypadButton b:
                string pad = ports.Pad(b.Device);
                if (!learning && !targets.ContainsKey(new(pad, ControlKind.Button, (int)b.ButtonIndex))) return;
                buttons.Button(pad, (int)b.ButtonIndex, b.Pressed, at);
                break;
            case InputEventJoypadMotion a:
                string port = ports.Pad(a.Device);
                if (!learning && !axes.Contains((port, (int)a.Axis))) return;
                buttons.Axis(port, (int)a.Axis, a.AxisValue, at);
                break;
            case InputEventMidi m:
                bool cc = m.Message == MidiMessage.ControlChange;
                int status = (int)m.Message;
                if (status < 16) status = status << 4 | m.Channel;
                buttons.Midi(ports.Midi(m.Device), status, cc ? m.ControllerNumber : m.Pitch,
                    cc ? m.ControllerValue : m.Velocity, at);
                break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    private void Changed(DeviceKey key, bool down, long at)
    {
        if (learning)
        {
            EmitSignal(SignalName.Observed, key.Token, key.Midi, down);
            return;
        }
        if (!targets.TryGetValue(key, out int index)) return;
        if (index < lanes) field!.DeviceEdge(at, index, down);
        else if (down) EmitSignal(SignalName.Command, actions[index - lanes]);
    }
}
