using YokkoNeko.Core;

namespace YokkoNeko.Windows.Audio.Native;

internal sealed record NativeWasapiDevice(
    string Id,
    string Name,
    bool IsDefault);

internal static class NativeWasapiDevices
{
    internal static unsafe string? DefaultId()
    {
        NativeAudioLibrary.EnsureLoaded();
        const int capacity = 512;
        char* id = stackalloc char[capacity];
        try
        {
            return NativeAudioInterop.GetWasapiDefaultId(id, capacity) == NativeAudioResult.Ok
                ? new string(id) : null;
        }
        catch (EntryPointNotFoundException)
        {
            // Older v14 libraries can still open explicitly requested exclusive streams.
            try { return Enumerate().FirstOrDefault(device => device.IsDefault)?.Id; }
            catch (NativeAudioException) { return null; }
        }
    }

    // Resolve on each new WASAPI stream so a change of default device also
    // updates the decoder and the prepared samples. Never change OS settings.
    internal static int SharedRate(string? deviceId)
    {
        NativeAudioLibrary.EnsureLoaded();
        try
        {
            if (NativeAudioInterop.GetWasapiMixRate(deviceId, out uint hz) == NativeAudioResult.Ok
                && hz is >= 8000 and <= 384000)
                return (int)hz;
        }
        catch (EntryPointNotFoundException) { } // Older compatible audio DLL.
        return 48000;
    }

    internal static unsafe IReadOnlyList<NativeWasapiDevice> Enumerate()
    {
        NativeAudioLibrary.EnsureLoaded();
        NativeAudioResult countResult =
            NativeAudioInterop.GetWasapiDeviceCount(out uint deviceCount);
        if (countResult != NativeAudioResult.Ok)
            throw new NativeAudioException(
                Issue.With("issue.audio.wasapi_list", countResult.Reason()));

        var devices = new List<NativeWasapiDevice>((int)deviceCount);
        for (uint index = 0; index < deviceCount; index++)
        {
            const int capacity = 512;
            var id = new char[capacity];
            var name = new char[capacity];
            fixed (char* idPointer = id)
            fixed (char* namePointer = name)
            {
                NativeAudioResult infoResult =
                    NativeAudioInterop.GetWasapiDeviceInfo(
                        index,
                        idPointer,
                        capacity,
                        namePointer,
                        capacity,
                        out uint isDefault);
                if (infoResult != NativeAudioResult.Ok)
                    continue;

                devices.Add(new NativeWasapiDevice(
                    terminatedString(id),
                    terminatedString(name),
                    isDefault != 0));
            }
        }

        return devices;
    }

    private static string terminatedString(char[] characters)
    {
        int terminator = Array.IndexOf(characters, '\0');
        return new string(
            characters,
            0,
            terminator < 0 ? characters.Length : terminator);
    }
}
