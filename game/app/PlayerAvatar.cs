using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.App;

// Keep one small local copy. A failed decode or write must leave the old portrait intact.
public partial class PlayerAvatar : Node
{
    [Signal] public delegate void UpdatedEventHandler(Texture2D? texture);
    [Signal] public delegate void FailedEventHandler(string message);
    private readonly CancellationTokenSource lifetime = new();
    private bool busy;

    public void Restore() => Update(null);
    public void Choose(string path) => Update(path);
    public void ResetAvatar() => Update("");

    private async void Update(string? source)
    {
        if (busy) return;
        busy = true;
        var token = lifetime.Token;
        string file = ProjectSettings.GlobalizePath("user://player-avatar.png");
        try
        {
            using var image = await Task.Run(() =>
            {
                if (source is null && !File.Exists(file)) return null;
                if (source == "")
                {
                    File.Delete(file);
                    return null;
                }
                using var original = new Image();
                var bytes = SongArtwork.Read(new(source ?? file), token);
                if (Gameplay.RasterImage.Decode(original, bytes) != Error.Ok)
                    throw new InvalidDataException("avatar.invalid");
                token.ThrowIfCancellationRequested();
                var size = original.GetSize();
                int side = Math.Min(size.X, size.Y);
                var square = original.GetRegion(new Rect2I((size.X - side) / 2, (size.Y - side) / 2, side, side));
                try
                {
                    if (side > 256) square.Resize(256, 256, Image.Interpolation.Lanczos);
                    if (source != null) Save(square, file, token);
                    square.GenerateMipmaps();
                    return square;
                }
                catch
                {
                    square.Dispose();
                    throw;
                }
            }, token);
            if (!token.IsCancellationRequested)
                EmitSignal(SignalName.Updated, image == null ? default(Variant) : ImageTexture.CreateFromImage(image));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested) return;
            string reason = ex is InvalidDataException ? "avatar.invalid" : "avatar.io_error";
            if (ex.Message != reason)
                reason = Core.Issue.With("issue.join", reason, Runtime.FailureReason.Describe(ex));
            EmitSignal(SignalName.Failed, reason);
        }
        finally { busy = false; }
    }

    private static void Save(Image image, string file, CancellationToken token)
    {
        var data = image.SavePngToBuffer();
        if (data.Length == 0) throw new IOException("avatar.io_error");
        string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temp, data);
            token.ThrowIfCancellationRequested();
            File.Move(temp, file, true);
        }
        finally { File.Delete(temp); }
    }

    public override void _ExitTree()
    {
        lifetime.Cancel();
        lifetime.Dispose();
    }
}
