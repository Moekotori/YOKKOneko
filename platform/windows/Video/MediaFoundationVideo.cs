using System;
using System.IO;
using System.Runtime.InteropServices;
using NAudio.MediaFoundation;
using YokkoNeko.Runtime.Play;
using static NAudio.MediaFoundation.MediaFoundationInterop;
using static NAudio.MediaFoundation.MediaFoundationAttributes;
using static NAudio.MediaFoundation.MF_SOURCE_READER_FLAG;

namespace YokkoNeko.Windows.Video;

// Synchronous Source Reader. All COM objects are opened, used and released
// on one background thread. No player, audio renderer or separate media clock.
internal sealed class MediaFoundationVideo : IVideoDecoder
{
    private const int Video = MF_SOURCE_READER_FIRST_VIDEO_STREAM;
    private static readonly Guid Processing = new("0f81da2c-b537-4672-a8b2-a681b17307a3");
    private static readonly Guid FrameSize = new("1652c33d-d6b2-4012-b834-72030849a37d");
    private static readonly Guid Stride = new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
    private static readonly Guid Rgb32 = new("00000016-0000-0010-8000-00aa00389b71");
    private IMFSourceReader? reader;
    [ComImport, Guid("7dc9d5f9-9ed9-44ec-9bbf-0600bb589fbb"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISurface
    {
        void Lock2D(out IntPtr top, out int stride);
        void Unlock2D();
    }
    private int pitch;
    private bool started;
    public int Width { get; private set; }
    public int Height { get; private set; }
    public int SourceWidth { get; }
    public int SourceHeight { get; }
    public double DurationMs { get; }
    public bool BottomUp { get; private set; }

    internal static IVideoDecoder Open(string path)
    {
        try { return new MediaFoundationVideo(path); }
        catch (COMException) when (OperatingSystem.IsWindows() &&
            Path.GetExtension(path).ToLowerInvariant() is ".mpg" or ".mpeg" or ".mpe" or ".m1v" or ".m2v")
        {
            return new MpegVideo(path);
        }
    }

    public MediaFoundationVideo(string path)
    {
        if (!OperatingSystem.IsWindows() || !Path.IsPathFullyQualified(path) || !File.Exists(path))
            throw new InvalidDataException("issue.video.unavailable");
        MFStartup(MF_VERSION, 0);
        started = true;
        try
        {
            var attributes = MediaFoundationApi.CreateAttributes(1);
            try
            {
                attributes.SetUINT32(Processing, 1);
                MFCreateSourceReaderFromURL(path, attributes, out reader);
            }
            finally { Release(attributes); }
            reader.SetStreamSelection(MF_SOURCE_READER_ALL_STREAMS, false);
            reader.SetStreamSelection(Video, true);
            DurationMs = ReadDuration(reader);
            reader.GetNativeMediaType(Video, 0, out var source);
            try
            {
                var (width, height) = Size(source);
                if (width <= 0 || height <= 0 || width > 8192 || height > 8192 || (long)width * height > 4096 * 2160)
                    throw new InvalidDataException("issue.video.size");
                SourceWidth = width;
                SourceHeight = height;
                double scale = Math.Min(1, Math.Min(1920d / width, 1080d / height));
                Width = Math.Max(2, (int)(width * scale) & ~1);
                Height = Math.Max(2, (int)(height * scale) & ~1);
            }
            finally { Release(source); }
            var format = MediaFoundationApi.CreateMediaType();
            try
            {
                format.SetGUID(MF_MT_MAJOR_TYPE, MediaTypes.MFMediaType_Video);
                format.SetGUID(MF_MT_SUBTYPE, Rgb32);
                format.SetUINT64(FrameSize, ((long)Width << 32) | (uint)Height);
                reader.SetCurrentMediaType(Video, IntPtr.Zero, format);
            }
            finally { Release(format); }
            CheckFormat();
        }
        catch { Dispose(); throw; }
    }

    private static double ReadDuration(IMFSourceReader source)
    {
        // MF_PD_DURATION is a VT_UI8 in hundred-nanosecond units. Some
        // containers omit it. End-of-stream still controls actual visibility.
        IntPtr value = Marshal.AllocCoTaskMem(24);
        try
        {
            Marshal.WriteInt64(value, 0, 0);
            Marshal.WriteInt64(value, 8, 0);
            Marshal.WriteInt64(value, 16, 0);
            if (source.GetPresentationAttribute(MF_SOURCE_READER_MEDIASOURCE, MF_PD_DURATION, value) >= 0 &&
                Marshal.ReadInt16(value) == (short)VarEnum.VT_UI8 && Marshal.ReadInt64(value, 8) is > 0 and var ticks)
                return ticks / 10000d;
        }
        catch (COMException) { }
        finally { Marshal.FreeCoTaskMem(value); }
        return double.PositiveInfinity;
    }

    private static (int, int) Size(IMFMediaType type)
    {
        type.GetUINT64(FrameSize, out long size);
        return ((int)(size >> 32), (int)size);
    }

    private void CheckFormat()
    {
        reader!.GetCurrentMediaType(Video, out var type);
        try
        {
            type.GetGUID(MF_MT_SUBTYPE, out var subtype);
            if (subtype != Rgb32 || Size(type) != (Width, Height))
                throw new InvalidDataException("issue.video.format");
            int stride;
            try { type.GetUINT32(Stride, out stride); }
            catch (COMException) { stride = Width * 4; }
            BottomUp = stride < 0;
            pitch = Math.Abs(stride);
            if (pitch < Width * 4 || pitch > 65536) throw new InvalidDataException("issue.video.stride");
        }
        finally { Release(type); }
    }

    public bool Seek(double timeMs)
    {
        // VT_I8 PROPVARIANT in hundred-nanosecond units. It holds no pointers.
        IntPtr position = Marshal.AllocCoTaskMem(24);
        try
        {
            Marshal.WriteInt64(position, 0, (long)VarEnum.VT_I8);
            Marshal.WriteInt64(position, 8, (long)(timeMs * 10000));
            Marshal.WriteInt64(position, 16, 0);
            reader!.SetCurrentPosition(Guid.Empty, position);
            return true;
        }
        // A seek past a short video is normal in practice mode. Keep the
        // reader available for the next retry instead of disabling it.
        catch (COMException ex) when (ex.HResult == unchecked((int)0xc00d36e5)) { return false; }
        finally { Marshal.FreeCoTaskMem(position); }
    }

    public bool Read(byte[] pixels, out double timeMs, out double durationMs)
    {
        timeMs = durationMs = 0;
        if (pixels.Length != Width * Height * 4) throw new ArgumentException("issue.video.frame_size");
        for (int i = 0; i < 64; i++)
        {
            reader!.ReadSample(Video, 0, out _, out var flags, out var stamp, out var sample);
            try
            {
                if ((flags & MF_SOURCE_READERF_ERROR) != 0) throw new InvalidDataException("issue.video.decode");
                if ((flags & MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED) != 0) CheckFormat();
                if (sample == null)
                {
                    if ((flags & MF_SOURCE_READERF_ENDOFSTREAM) != 0) return false;
                    continue;
                }
                timeMs = unchecked((long)stamp) / 10000d;
                try
                {
                    sample.GetSampleDuration(out long duration);
                    durationMs = Math.Clamp(duration / 10000d, 1, 10000);
                }
                catch (COMException) { durationMs = 1000d / 30; }
                sample.ConvertToContiguousBuffer(out var buffer);
                try
                {
                    if (buffer is ISurface surface)
                    {
                        surface.Lock2D(out IntPtr top, out int stride);
                        try
                        {
                            BottomUp = stride < 0;
                            int step = Math.Abs(stride);
                            int row = Width * 4;
                            if (top == IntPtr.Zero || step < row || step > 65536)
                                throw new InvalidDataException("issue.video.buffer");
                            if (BottomUp) top += (Height - 1) * stride;
                            if (step == row) Marshal.Copy(top, pixels, 0, pixels.Length);
                            else for (int y = 0; y < Height; y++)
                                Marshal.Copy(top + y * step, pixels, y * row, row);
                        }
                        finally { surface.Unlock2D(); }
                        return true;
                    }
                    buffer.Lock(out var start, out _, out int count);
                    try
                    {
                        int row = Width * 4;
                        if (start == IntPtr.Zero || count < (Height - 1) * pitch + row)
                            throw new InvalidDataException("issue.video.incomplete");
                        if (row == pitch) Marshal.Copy(start, pixels, 0, pixels.Length);
                        else for (int y = 0; y < Height; y++)
                            Marshal.Copy(start + y * pitch, pixels, y * row, row);
                    }
                    finally { buffer.Unlock(); }
                }
                finally { Release(buffer); }
                return true;
            }
            finally { if (sample != null) Release(sample); }
        }
        throw new InvalidDataException("issue.video.empty");
    }

    private static void Release(object instance)
    {
        if (OperatingSystem.IsWindows()) Marshal.ReleaseComObject(instance);
    }

    public void Dispose()
    {
        if (reader != null) Release(reader);
        reader = null;
        if (started) MFShutdown();
        started = false;
    }
}
