using YokkoNeko.Runtime.Audio;
using YokkoNeko.Windows.Audio;
using YokkoNeko.Windows.Audio.Native;

internal static class WasapiPolicyChecks
{
    private sealed class TestTime : TimeProvider
    {
        internal long Now;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Now;
    }

    public static async Task RunAsync()
    {
        var request = new AudioEngineStartRequest("", AudioBackendKind.SharedWasapi, "no-such-endpoint", 48000, 0);
        var manual = request with { PreferExclusive = true };
        if (WasapiPlaybackPolicy.CanProbe(request) || !WasapiPlaybackPolicy.CanProbe(manual) ||
            WasapiPlaybackPolicy.CanProbe(manual with { PreferredBufferSize = 64 }) ||
            WasapiPlaybackPolicy.CanProbe(manual with { PreferredBackend = AudioBackendKind.WasapiExclusive }) ||
            WasapiPlaybackPolicy.CanProbe(manual with { PreferredBackend = AudioBackendKind.Asio }))
            throw new InvalidOperationException("Only opted-in automatic shared requests may probe exclusive.");

        if (WasapiFailure.Classify(unchecked((int)0x8889000A), 5) != ExclusiveOutputIssue.InUse ||
            WasapiFailure.Classify(unchecked((int)0x8889000E), 5) != ExclusiveOutputIssue.Disabled ||
            WasapiFailure.Classify(unchecked((int)0x88890008), 4) != ExclusiveOutputIssue.Format ||
            WasapiFailure.Classify(-1, 16) != ExclusiveOutputIssue.LongPeriod ||
            WasapiFailure.Classify(-1, 18) != ExclusiveOutputIssue.Unstable ||
            WasapiFailure.Classify(-1, 19) != ExclusiveOutputIssue.Clock)
            throw new InvalidOperationException("Incorrect WASAPI fallback reason.");

        if (!OperatingSystem.IsWindows()) return;
        // No stream or output driver is opened by the default endpoint lookup.
        var defaultRequest = await new WasapiPlaybackPolicy().ResolveAsync(manual with { DeviceId = "" }, default);
        if (defaultRequest.PreferredBackend == AudioBackendKind.WasapiExclusive &&
            string.IsNullOrWhiteSpace(defaultRequest.DeviceId))
            throw new InvalidOperationException("Checked open must pin the default endpoint.");
        try
        {
            var fixedRequest = await new WasapiPlaybackPolicy().ResolveAsync(request with
                { PreferredBackend = AudioBackendKind.WasapiExclusive, DeviceId = null }, default);
            if (string.IsNullOrWhiteSpace(fixedRequest.DeviceId) || fixedRequest.PreferExclusive ||
                fixedRequest.PreferredBackend != AudioBackendKind.WasapiExclusive)
                throw new InvalidOperationException("Fixed exclusive must pin the default without enabling fallback.");
        }
        catch (WasapiOpenException ex) when (ex.ExclusiveIssue == ExclusiveOutputIssue.Unavailable &&
            NativeWasapiDevices.DefaultId() == null) { }
        var time = new TestTime();
        var policy = new WasapiPlaybackPolicy(time);
        var attempt = await policy.ResolveAsync(manual, default);
        if (attempt.PreferredBackend != AudioBackendKind.WasapiExclusive)
            throw new InvalidOperationException("Missing first attempt.");
        var shared = policy.Reject(attempt, ExclusiveOutputIssue.InUse);
        if (shared != manual || await policy.ResolveAsync(manual, default) != shared ||
            policy.Fallback != ExclusiveOutputIssue.InUse)
            throw new InvalidOperationException("Busy endpoint requested again on immediate retry.");
        time.Now += 2000;
        if (await policy.ResolveAsync(manual, default) != attempt || policy.Fallback != ExclusiveOutputIssue.None)
            throw new InvalidOperationException("Transient busy state blocked a later attempt.");
        policy.Reject(attempt, ExclusiveOutputIssue.Unstable);
        time.Now += 3000;
        if (await policy.ResolveAsync(manual, default) != shared ||
            (await policy.ResolveAsync(manual with { PreferredSampleRate = 44100 }, default)).PreferredBackend
                != AudioBackendKind.WasapiExclusive)
            throw new InvalidOperationException("Failed check was not scoped to the selected format.");
        policy.Reject(attempt, ExclusiveOutputIssue.Clock);
        if ((await policy.ResolveAsync(manual with { DeviceId = "different" }, default)).PreferredBackend
                != AudioBackendKind.WasapiExclusive || policy.Fallback != ExclusiveOutputIssue.None)
            throw new InvalidOperationException("Failed check followed the user to another endpoint.");
        policy.Reject(attempt, ExclusiveOutputIssue.Unstable);
        time.Now += 15000;
        if (await policy.ResolveAsync(manual, default) != attempt)
            throw new InvalidOperationException("An unstable device was blacklisted permanently.");

        // The invalid id ensures the native entry point cannot open any hardware.
        using var core = new NativeAudioCore(48000, 2, 8, 0);
        core.FinishPcm();
        core.Start();
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        try
        {
            policy.OpenChecked(core, attempt, cancel.Token);
            throw new InvalidOperationException("Cancelled startup was accepted.");
        }
        catch (OperationCanceledException) { }
        try
        {
            policy.OpenChecked(core, attempt, default);
            throw new InvalidOperationException("Invalid device was accepted.");
        }
        catch (WasapiOpenException ex) when (ex.ExclusiveIssue == ExclusiveOutputIssue.Unavailable)
        {
            if (core.GetStatus() is not { DeviceFramesRendered: 0, CallbackCount: 0, State: NativeAudioState.Running })
                throw new InvalidOperationException("Failed check affected song counters.");
        }
    }
}
