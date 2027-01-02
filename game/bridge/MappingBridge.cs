using Godot;
using YokkoNeko.Gameplay;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

// Untimed practice uses the same logical bindings and contact merging as play.
public partial class MappingBridge : Node
{
    private readonly LaneContacts contacts = new();
    private LaneBindings bindings = null!;
    private SevenKeyPractice practice = null!;
    public int Total => practice.Count;
    public int Completed => practice.Completed;
    public int FirstTry => practice.FirstTry;
    public int Streak => practice.Streak;
    public int Held => practice.Held;
    public int Wrong => practice.Wrong;
    public bool Incomplete => practice.Incomplete;
    public bool ReadyToRelease => practice.ReadyToRelease;
    public int Missed => practice.Missed;
    public int Prompt(int ahead) => practice.Prompt(ahead);

    public void Begin(int lesson, int[] keys, int alternate, int[] extra)
    {
        bindings = new(keys, new(3, alternate), extra);
        practice = new((MappingLesson)lesson);
        contacts.Reset();
    }

    public void Release()
    {
        contacts.Reset();
        bindings.Reset();
        practice.Release();
    }

    public void Review()
    {
        Release();
        practice.Review();
    }

    public bool Handle(InputEvent input, int target)
    {
        if (input is InputEventScreenTouch touch)
        {
            if (contacts.Touch(touch, target, out int lane, out bool down)) practice.Input(lane, down);
            return lane >= 0;
        }
        if (!bindings.Handle(input, 0, out int index, out bool pressed, out bool edge, out bool pulse))
            return false;
        if (edge && contacts.Changed(index, pressed)) practice.Input(index, pressed);
        if (edge && pulse && contacts.Changed(index, false)) practice.Input(index, false);
        return input is InputEventKey || edge;
    }
}
