namespace YokkoNeko.App;

public partial class WindowsPreview : Bridge.SongPreview
{
    public WindowsPreview()
    {
#if GODOT_WINDOWS
        Calculator = Windows.Difficulty.MinaCalc.TryRate;
#endif
    }
}
