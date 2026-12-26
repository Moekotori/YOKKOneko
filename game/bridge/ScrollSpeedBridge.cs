using Godot;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Bridge;

// A picker can edit the exact same scroll settings without instantiating a stage.
public partial class ScrollSpeedBridge : RefCounted
{
    internal ManiaScroll Current { get; private set; } = new(ManiaScroll.Default);
    public double[] SpeedRange(bool cmod) =>
        [new ManiaScroll(ManiaScroll.Minimum).Display(cmod), new ManiaScroll(ManiaScroll.Maximum).Display(cmod),
            cmod ? 1 : ManiaScroll.Step, cmod ? 10 : 1];
    public double ScrollSpeed() => Current.Speed;
    public void RestoreScrollSpeed(double value) => Current = new ManiaScroll(value);
    public double DisplaySpeed(bool cmod) => Current.Display(cmod);
    public void SetScrollSpeed(double value, bool cmod) => Current = ManiaScroll.FromDisplay(value, cmod);
}
