using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;
using YokkoNeko.Runtime.Play;
#if GODOT_WINDOWS
using YokkoNeko.Windows.Input;
#endif

namespace YokkoNeko.App;

// A shortcut editor or play scene owns the ports until it leaves the tree.
// Reuse the same slot for a reconnected pad without renumbering its siblings.
internal sealed class ControllerPorts(ControllerButtons buttons) : IDisposable
{
    private readonly Dictionary<int, string> pads = new();
    private readonly Dictionary<string, string> names = new();
    private readonly Dictionary<int, string> midi = new();
    private readonly HashSet<string> wanted = new();
    private bool listening;
    private bool capturing;
    public int Unavailable { get; private set; }
    public int PadCount => pads.Count;
    public int MidiCount => midi.Count;
    public string Label(string port) => names.GetValueOrDefault(port, port);
    public string Inventory => string.Join("\n", names.Values);

    public void ScanPads()
    {
        foreach (var id in Input.GetConnectedJoypads()) ConnectPad(id);
    }

    public void ConnectPad(int id)
    {
        if (pads.ContainsKey(id)) return;
        string guid = Input.GetJoyGuid(id), name = Input.GetJoyName(id);
        string model = string.IsNullOrEmpty(guid) ? name : guid;
        int slot = 1;
        while (pads.ContainsValue($"H{slot}:{model}")) slot++;
        string port = $"H{slot}:{model}";
        pads.Add(id, port);
        names[port] = $"{name} #{slot}";
    }

    public void DisconnectPad(int id, long at)
    {
        if (!pads.Remove(id, out var port)) return;
        names.Remove(port);
        buttons.Release(port, false, at);
    }

    public string Pad(int id) => pads.TryGetValue(id, out string? port) ? port : $"HID #{id + 1}";
    public string Midi(int id) => midi.TryGetValue(id, out string? port) ? port : $"MIDI #{id + 1}";

    // Empty filter means learning. Play opens only the ports actually in the profile.
    public void Listen(string[]? tokens)
    {
        CloseMidi();
        wanted.Clear();
        if (tokens == null) return;
        foreach (var token in tokens)
            if (DeviceKey.TryParse(token, out var key) && key.Midi) wanted.Add(key.Port);
        listening = tokens.Length == 0 || wanted.Count != 0;
        if (listening) Rescan();
    }

    public void Refresh()
    {
        if (!listening) return;
        CloseMidi();
        listening = true;
        Rescan();
    }

    public void Rescan()
    {
        if (DisplayServer.GetName() == "headless") return;
#if GODOT_WINDOWS
        count = MidiPort.Count;
        nextPoll = Stopwatch.GetTimestamp() + Stopwatch.Frequency;
        var devices = new string[Math.Min(count, 128)];
        for (int i = 0; i < devices.Length; i++) devices[i] = MidiPort.Name((uint)i);
        // Keep healthy inputs open on hotplug. In particular, connecting a new
        // keyboard must not release a chord still held on another keyboard.
        var previous = new Dictionary<string, MidiPort>();
        foreach (var (port, input) in receivers) previous.Add(port, input);
        receivers.Clear();
        midi.Clear();
        Unavailable = 0;
#else
        if (OS.GetName() is not ("Linux" or "macOS")) return;
        OS.OpenMidiInputs();
        opened = true;
        var devices = OS.GetConnectedMidiInputs();
#endif
        var slots = new Dictionary<string, int>();
        for (int id = 0; id < devices.Length; id++)
        {
            string name = devices[id];
            if (string.IsNullOrEmpty(name)) { Unavailable++; continue; }
            int slot = slots[name] = slots.GetValueOrDefault(name) + 1;
            string port = $"M{slot}:{name}";
            if (wanted.Count != 0 && !wanted.Contains(port)) continue;
#if GODOT_WINDOWS
            if (!previous.Remove(port, out var input))
            {
                input = MidiPort.Open((uint)id);
                if (input == null) { Unavailable++; continue; }
                input.Capture(capturing);
            }
            receivers.Add((port, input));
#endif
            midi[id] = port;
            names[port] = $"{name} #{slot}";
        }
#if GODOT_WINDOWS
        long at = Stopwatch.GetTimestamp();
        foreach (var (port, receiver) in previous)
        {
            receiver.Dispose();
            names.Remove(port);
            buttons.Release(port, true, at);
        }
#endif
    }

#if GODOT_WINDOWS
    private readonly List<(string Port, MidiPort Input)> receivers = new();
    private uint count;
    private long nextPoll;
#else
    private bool opened;
#endif

    public bool TopologyChanged(long now)
    {
#if GODOT_WINDOWS
        if (listening && nextPoll != 0 && now >= nextPoll)
        {
            nextPoll = now + Stopwatch.Frequency;
            return count != MidiPort.Count;
        }
#endif
        return false;
    }

    public void Capture(bool active)
    {
        capturing = active;
#if GODOT_WINDOWS
        foreach (var (_, input) in receivers) input.Capture(active);
#endif
    }

    // Drain in timestamp order before the round advances to this frame.
    public bool Drain(long through)
    {
#if GODOT_WINDOWS
        while (receivers.Count > 0)
        {
            int first = -1;
            MidiPort.Packet packet = default;
            for (int i = 0; i < receivers.Count; i++)
            {
                var input = receivers[i].Input;
                if (input.Lost) return false;
                if (!input.Peek(out var next) || next.At > through || first >= 0 && next.At >= packet.At) continue;
                first = i;
                packet = next;
            }
            if (first < 0) break;
            var (port, receiver) = receivers[first];
            receiver.Pop();
            buttons.Midi(port, packet.Data & 255, packet.Data >> 8 & 255, packet.Data >> 16 & 255, packet.At);
        }
#endif
        return true;
    }

    private void CloseMidi()
    {
        listening = false;
#if GODOT_WINDOWS
        foreach (var (_, input) in receivers) input.Dispose();
        receivers.Clear();
        nextPoll = 0;
#else
        if (opened) OS.CloseMidiInputs();
        opened = false;
#endif
        long now = Stopwatch.GetTimestamp();
        foreach (var port in midi.Values)
        {
            names.Remove(port);
            buttons.Release(port, true, now);
        }
        midi.Clear();
        Unavailable = 0;
    }

    public void Dispose() => CloseMidi();
}
