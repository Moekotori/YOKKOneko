using System.Globalization;
using System.Linq;
using Godot;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Bridge;

// A picker can edit the exact same scroll settings without instantiating a stage.
public partial class ScrollSpeedBridge : RefCounted
{
    internal ManiaScroll Current { get; private set; } = new(ManiaScroll.Default);
    public string[] SpeedUnits() => ScrollScale.All.Select(scale => scale.Id).ToArray();
    public double[] SpeedRange(int unit)
    {
        var scale = ScrollScale.All[unit];
        return [ManiaScroll.Minimum, ManiaScroll.Maximum, scale.Step, scale.FineStep];
    }
    public double ScrollSpeed() => Current.Speed;
    public double ChartWindowMs(double rate) => Current.ChartWindowMs(rate);
    public void RestoreScrollSpeed(double value) => Current = new ManiaScroll(value);
    // ConfigFile's numeric text can lose the last digits of a reciprocal speed.
    public string SpeedText() => Current.Speed.ToString("R", CultureInfo.InvariantCulture);
    public void RestoreSpeedText(string text)
    {
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            RestoreScrollSpeed(value);
    }
    public double[] EquivalentSpeeds() => ScrollScale.All.Select(scale => scale.Value(Current)).ToArray();
    public void SetScrollSpeed(double value, int unit) =>
        Current = ScrollScale.All[unit].FromValue(value);
    public void SetRailSpeed(double value, int unit, bool fine) =>
        Current = ScrollScale.All[unit].FromRail(value, fine);
    public void NudgeSpeed(int direction, int unit, bool fine) =>
        Current = ScrollScale.All[unit].Nudge(Current, direction, fine);
}
