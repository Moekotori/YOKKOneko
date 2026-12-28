using Godot;

namespace YokkoNeko.Gameplay;

// BMS skins decorate the same note projection, input lanes and feedback clock.
internal interface IBmsStage
{
    void Frame(float left, float width, bool translucent);
    void Line(float left, float width, float hit);
    float KeyBottom(float hit);
    void Key(StageKey key, int i, float center, float width, float hit, Color accent, Font font, string caption);
}
