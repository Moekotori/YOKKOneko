using System;
using Godot;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Gameplay;

// Pass the inherited transform down the small, bounded actor tree without scene nodes or heap allocations.
internal readonly struct ActorPainter(SkinTextures textures, NoteModelView[] models, CanvasItem canvas,
    double time, int beat, float start, float end, float endX, bool loop, ActorEvent trigger, double age)
{
    public void Draw(Sprite sprite, Rect2 rect, Color? tint, int? cell, bool mirror, bool flipY,
        float rotation = 0, float tiltX = 0, float tiltY = 0, int? state = null)
    {
        rotation += sprite.Rotation;
        if (sprite.Commands != null || sprite.ScriptSlot != null)
        {
            var pose = sprite.Commands == null ? ActorPose.Identity :
                ActorPose.Sample(sprite.Commands, time, textures.Beats, trigger, age);
            if (sprite.ScriptSlot is int slot) textures.Playback?.Apply(slot, ref pose);
            if (pose.Tint.W <= 0 || pose.Scale.X == 0 || pose.Scale.Y == 0) return;
            var center = rect.GetCenter() + new Vector2(pose.Offset.X, pose.Offset.Y).Rotated(Mathf.DegToRad(rotation)) * (rect.Size.X / 64);
            rect.Size *= new Vector2(Math.Min(16, Math.Abs(pose.Scale.X)), Math.Min(16, Math.Abs(pose.Scale.Y)));
            rect.Position = center - rect.Size / 2;
            mirror ^= pose.Scale.X < 0;
            flipY ^= pose.Scale.Y < 0;
            rotation += pose.Rotation.Z;
            tiltX += pose.Rotation.X;
            tiltY += pose.Rotation.Y;
            tint = (tint ?? Colors.White) * new Color(pose.Tint.X, pose.Tint.Y, pose.Tint.Z, pose.Tint.W);
            state = pose.State ?? state;
        }
        if (sprite.Layers is { } layers)
        {
            foreach (var layer in layers)
                Draw(layer, rect, tint, cell, mirror, flipY, rotation, tiltX, tiltY, state);
            return;
        }
        if (sprite.Quad)
        {
            canvas.DrawSetTransform(rect.GetCenter(), Mathf.DegToRad(rotation));
            canvas.DrawRect(new Rect2(-rect.Size / 2, rect.Size), tint ?? Colors.White);
            canvas.DrawSetTransform(Vector2.Zero);
            return;
        }
        if (sprite.Model is int model)
        {
            if ((uint)model >= models.Length) return;
            canvas.DrawSetTransform(rect.GetCenter(), Mathf.DegToRad(rotation),
                new Vector2(mirror ? -1 : 1, flipY ? -1 : 1));
            canvas.DrawTextureRectRegion(models[model].Frame(time, tiltX, tiltY), new(-rect.Size / 2, rect.Size),
                new Rect2(0, start * NoteModelView.Size, endX * NoteModelView.Size, (end - start) * NoteModelView.Size), tint ?? Colors.White);
            canvas.DrawSetTransform(Vector2.Zero);
            return;
        }
        textures.DrawImage(canvas, sprite, rect, time, beat, start, end, tint, cell, endX, loop, mirror, flipY, rotation, state);
    }
}
