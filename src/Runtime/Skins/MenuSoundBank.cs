using YokkoNeko.Runtime.Audio;

namespace YokkoNeko.Runtime.Skins;

// A menu skin is immutable while in use. Decode only its four interface samples.
public sealed class MenuSoundBank(ISkinStore store, Guid id)
{
    private readonly PreparedAudioSampleHandle?[] handles = new PreparedAudioSampleHandle?[4];
    private IPreparedAudioSamplePlayback? playback;
    public bool HasSounds { get; private set; }

    public async ValueTask BindAsync(IPreparedAudioSamplePlayback output, CancellationToken token)
    {
        playback = null;
        Array.Clear(handles);
        HasSounds = false;
        try
        {
            using var files = store.OpenSounds(id, token, menu: true);
            if (files.Paths.Count == 0) return;
            await output.PrepareSamplesAsync(files.Paths.Values.ToArray(), token).ConfigureAwait(false);
            foreach (var (slot, path) in files.Paths)
            {
                int index = slot - SkinSoundBank.MenuStart;
                if ((uint)index < handles.Length && output.TryGetPreparedSampleHandle(path, out var handle))
                {
                    handles[index] = handle;
                    HasSounds = true;
                }
            }
            playback = output;
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            // A missing or damaged optional skin must not prevent preview playback.
        }
    }

    public bool Trigger(int kind) =>
        (uint)kind < handles.Length && (handles[kind] ?? handles[0]) is { } handle &&
        playback?.TriggerPreparedSample(handle, .65) == true;
}
