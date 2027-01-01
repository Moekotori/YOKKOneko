using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Runtime.Play;

// A single round owns the decoders. Image-only planes never start a worker.
public sealed class VideoTracks : IDisposable
{
    private readonly VideoSequence?[] planes = new VideoSequence?[BgaTimeline.PlaneCount];
    public VideoSequence? this[BgaPlane plane] => planes[(int)plane];

    public VideoTracks(StoryVideo[] videos, Func<string, IVideoDecoder> open)
    {
        try
        {
            foreach (var group in videos.GroupBy(clip => clip.Plane))
                planes[(int)group.Key] = new(group.ToArray(), open);
        }
        catch { Dispose(); throw; }
    }

    public void Dispose()
    {
        foreach (var plane in planes) plane?.Dispose();
    }
}
