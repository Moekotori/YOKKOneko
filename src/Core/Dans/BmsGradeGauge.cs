using YokkoNeko.Core.Play;

namespace YokkoNeko.Core.Dans;

// CLASS_LR2 parameters, normalized to the same 0..1 range as the gameplay HUD.
// https://github.com/exch-bms2/beatoraja/blob/master/src/bms/player/beatoraja/play/GaugeProperty.java
internal static class BmsGradeGauge
{
    internal static double Change(Grade grade, double health)
    {
        double delta = grade switch
        {
            Grade.Perfect or Grade.Great => .001,
            Grade.Good => .0005,
            Grade.Ok => -.02,
            _ => -.03
        };
        return delta < 0 && health <= .3 ? delta * .6 : delta;
    }
}
