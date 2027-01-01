namespace YokkoNeko.App;

public partial class WindowsPreview : Bridge.SongPreview
{
    public WindowsPreview()
    {
#if GODOT_WINDOWS
        Calculator = Windows.Difficulty.MinaCalc.TryRate;
        DanEstimator = new Windows.Mixed.MixedEstimator();
        Pressure = Windows.Difficulty.MinaCalc.TryPressure;
        Ratings = new(Windows.Difficulty.MinaCalc.TryScore, Windows.Difficulty.MinaCalc.TryAggregate);
#endif
    }
}
