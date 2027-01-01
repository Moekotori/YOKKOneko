namespace YokkoNeko.Runtime.Play;

// Shared by learning and play. Ignore repeats, preserve both edges of a fast
// direction reversal and release only the originating port/channel on reset.
public sealed class ControllerButtons(Action<DeviceKey, bool, long> changed, Predicate<DeviceKey>? accepts = null)
{
    private readonly HashSet<DeviceKey> held = new(64);
    private readonly List<DeviceKey> releases = new(64);

    public void Reset() => held.Clear();

    public void Button(string port, int button, bool down, long at)
    {
        if ((uint)button < 256) Set(new(port, ControlKind.Button, button), down, at);
    }

    public void Axis(string port, int axis, float value, long at)
    {
        if ((uint)axis >= 32 || !float.IsFinite(value)) return;
        if (value <= .35f) Set(new(port, ControlKind.Positive, axis), false, at);
        if (value >= -.35f) Set(new(port, ControlKind.Negative, axis), false, at);
        if (value >= .60f) Set(new(port, ControlKind.Positive, axis), true, at);
        if (value <= -.60f) Set(new(port, ControlKind.Negative, axis), true, at);
    }

    public void Midi(string port, int status, int number, int value, long at)
    {
        if ((uint)status > 255 || (uint)number >= 128 || (uint)value >= 128) return;
        int channel = status & 15;
        switch (status >> 4)
        {
            case 8 or 9:
                Set(new(port, ControlKind.Note, number, channel), status >= 0x90 && value != 0, at);
                break;
            case 11 when number < 120:
                if (value >= 64 || value <= 47)
                    Set(new(port, ControlKind.Controller, number, channel), value >= 64, at);
                break;
            case 11 when number is 120 or 121 or >= 123:
                Release(port, true, at, channel, number switch
                {
                    120 => null,
                    121 => ControlKind.Controller,
                    _ => ControlKind.Note
                });
                break;
            case 15 when status == 0xff:
                Release(port, true, at);
                break;
        }
    }

    public void Release(string port, bool midi, long at, int channel = -1, ControlKind? kind = null)
    {
        releases.Clear();
        foreach (var key in held)
            if (key.Port == port && key.Midi == midi && (channel < 0 || key.Channel == channel) &&
                (!kind.HasValue || key.Kind == kind)) releases.Add(key);
        foreach (var key in releases) Set(key, false, at);
        releases.Clear();
    }

    private void Set(DeviceKey key, bool down, long at)
    {
        if (down && accepts != null && !accepts(key)) return;
        if (down ? held.Add(key) : held.Remove(key)) changed(key, down, at);
    }
}
