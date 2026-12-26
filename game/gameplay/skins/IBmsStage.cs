using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// BMS skins decorate the same note projection, input lanes and feedback clock.
internal interface IBmsStage
{
    void Frame(float left, float width);
    void Line(float left, float width, float hit);
    void Key(PlayFrame play, int i, float center, float width, float hit, Color accent, Font font, string caption);
    void Gauge(float left, float width, float hit, PlayFrame play);
    bool HasRating(PlayFrame play);
    void Result(PlayFrame play, string combo, float center, float width, float hit);
}
