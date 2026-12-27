using System;
using System.IO;
using System.Runtime.InteropServices;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Mobile.Video;

// The owning VideoFrames worker opens, seeks, reads and disposes this stream.
internal sealed class MobileVideo : IVideoDecoder
{
    private const string Library = "yokko_video_native";
    private readonly Info info;
    private nint handle;

    public int Width => info.Width;
    public int Height => info.Height;
    public int SourceWidth => info.SourceWidth;
    public int SourceHeight => info.SourceHeight;
    public double DurationMs => info.DurationMs > 0 ? info.DurationMs : double.PositiveInfinity;
    public bool BottomUp => false;

    internal MobileVideo(string path)
    {
        if (!Path.IsPathFullyQualified(path)) throw new InvalidDataException("issue.video.unavailable");
        handle = OpenStream(path, out info);
        if (handle == 0) throw new InvalidDataException("issue.video.unavailable");
    }

    public bool Seek(double timeMs) => SeekStream(handle, timeMs) != 0;

    public bool Read(byte[] pixels, out double timeMs, out double durationMs)
    {
        int status = ReadFrame(handle, pixels, pixels.Length, out timeMs, out durationMs);
        if (status < 0) throw new InvalidDataException("issue.video.decode");
        return status == 1;
    }

    public void Dispose()
    {
        if (handle == 0) return;
        CloseStream(handle);
        handle = 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Info
    {
        public int Width, Height, SourceWidth, SourceHeight;
        public double DurationMs;
    }

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "yokko_video_open")]
    private static extern nint OpenStream([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out Info details);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "yokko_video_seek")]
    private static extern int SeekStream(nint stream, double ms);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "yokko_video_read")]
    private static extern int ReadFrame(nint stream, [Out] byte[] pixels, int length, out double time, out double duration);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "yokko_video_close")]
    private static extern void CloseStream(nint stream);
}
