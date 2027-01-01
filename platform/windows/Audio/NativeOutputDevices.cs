using YokkoNeko.Windows.Audio.Native;

namespace YokkoNeko.Windows.Audio;

internal static class NativeOutputDevices
{
    internal static bool Mobile => OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();
    private static string MobileName => OperatingSystem.IsAndroid() ? "AAudio" : "RemoteIO";

    internal static IReadOnlyList<AudioBackendCapabilities> SupportedBackends
    {
        get
        {
            bool available = NativeAudioLibrary.IsAvailable;
            if (Mobile) return [new(AudioBackendKind.Mobile, false, false, false, MobileName, available)];
            bool asioAvailable = available && NativeAsioDevices.IsBackendAvailable;
            return
            [
                new(
                    AudioBackendKind.WasapiExclusive,
                    true,
                    true,
                    false,
                    "Yokko native event-driven WASAPI exclusive output.", available),
                new(
                    AudioBackendKind.SharedWasapi,
                    false,
                    false,
                    false,
                    "Yokko native WASAPI shared output.", available),
                new(
                    AudioBackendKind.Asio,
                    true,
                    true,
                    true,
                    "Yokko native output-only ASIO driver path.",
                    asioAvailable),
            ];
        }
    }

    internal static async ValueTask<IReadOnlyList<AudioDeviceInfo>> GetOutputDevicesAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Mobile) return [];
        return await Task.Run<IReadOnlyList<AudioDeviceInfo>>(
            () =>
            {
                IReadOnlyList<NativeWasapiDevice> wasapiDevices;
                NativeAudioException? wasapiFailure = null;
                try
                {
                    wasapiDevices = NativeWasapiDevices.Enumerate();
                }
                catch (NativeAudioException ex)
                {
                    wasapiFailure = ex;
                    wasapiDevices = [];
                }
                IReadOnlyList<NativeAsioDevice> asioDevices;
                try
                {
                    asioDevices = NativeAsioDevices.Enumerate();
                }
                catch (NativeAudioException)
                {
                    // Optional ASIO discovery must never hide otherwise valid
                    // Windows endpoints.
                    asioDevices = [];
                }
                if (wasapiFailure != null && asioDevices.Count == 0)
                    throw wasapiFailure;
                return wasapiDevices
                       .SelectMany(device => new[]
                       {
                           new AudioDeviceInfo(
                               device.Id,
                               device.Name,
                               AudioBackendKind.WasapiExclusive,
                               [],
                               [],
                               device.IsDefault),
                           new AudioDeviceInfo(
                               device.Id,
                               device.Name,
                               AudioBackendKind.SharedWasapi,
                               [],
                               [],
                               device.IsDefault),
                       })
                       .Concat(asioDevices.Select(device =>
                           new AudioDeviceInfo(
                               device.Id,
                               device.Name,
                               AudioBackendKind.Asio,
                               [],
                               [],
                               device.IsDefault)))
                       .ToArray();
            },
            cancellationToken).ConfigureAwait(false);
    }

    internal static string ResolveDeviceName(
        string? deviceId,
        AudioBackendKind backend)
    {
        if (Mobile) return MobileName;
        if (backend != AudioBackendKind.Asio)
        {
            return string.IsNullOrWhiteSpace(deviceId)
                ? "Default Windows output"
                : deviceId;
        }

        try
        {
            IReadOnlyList<NativeAsioDevice> devices =
                NativeAsioDevices.Enumerate();
            if (string.IsNullOrWhiteSpace(deviceId))
            {
                return devices.FirstOrDefault()?.Name
                       ?? "Default ASIO driver";
            }

            return devices.FirstOrDefault(
                       device => device.Id == deviceId)?.Name
                   ?? deviceId;
        }
        catch (NativeAudioException)
        {
            return string.IsNullOrWhiteSpace(deviceId)
                ? "Default ASIO driver"
                : deviceId;
        }
    }
}
