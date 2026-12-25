#include "mobile_output.hpp"
#import <AVFoundation/AVFoundation.h>
#import <AudioToolbox/AudioToolbox.h>
#include <mach/mach_time.h>
#include <algorithm>
#include <cmath>

namespace yokko::audio
{
    struct MobileOutput::Impl
    {
        AudioEngine& engine;
        AudioUnit unit = nullptr;
        RenderClock clock;
        uint64_t frames = 0;
        double nanos = 1;
        uint32_t latency = 0;
        bool active = false;

        explicit Impl(AudioEngine& owner) : engine(owner) {}
        ~Impl()
        {
            if (unit)
            {
                AudioOutputUnitStop(unit);
                AudioUnitUninitialize(unit);
                AudioComponentInstanceDispose(unit);
            }
            if (active)
            {
                @autoreleasepool
                {
                    [[AVAudioSession sharedInstance] setActive:NO
                        withOptions:AVAudioSessionSetActiveOptionNotifyOthersOnDeactivation error:nullptr];
                }
            }
        }
        static OSStatus fill(void* context, AudioUnitRenderActionFlags*, const AudioTimeStamp* stamp,
            UInt32, UInt32 count, AudioBufferList* data) noexcept
        {
            auto& out = *static_cast<Impl*>(context);
            if (!data || data->mNumberBuffers != 1 || !data->mBuffers[0].mData ||
                data->mBuffers[0].mDataByteSize < count * 2 * sizeof(float))
            {
                out.engine.report_output_failure(kAudio_ParamError, 5);
                return kAudio_ParamError;
            }
            const uint64_t now = device_time_100ns();
            uint64_t pending = out.latency;
            if (stamp && (stamp->mFlags & kAudioTimeStampHostTimeValid) != 0)
            {
                auto when = static_cast<uint64_t>(stamp->mHostTime * out.nanos / 100.0);
                if (when > now && when - now < 10000000ULL)
                    pending = (when - now) * out.engine.sample_rate() / 10000000ULL;
            }
            out.engine.report_presented_position(out.frames - std::min(out.frames, pending),
                static_cast<uint32_t>(pending), now);
            out.clock.render(out.engine, static_cast<float*>(data->mBuffers[0].mData), count);
            out.frames += count;
            return noErr;
        }
    };

    MobileOutput::MobileOutput(AudioEngine& owner) : impl(std::make_unique<Impl>(owner)) {}
    MobileOutput::~MobileOutput() = default;
    yokko_audio_result MobileOutput::open(const yokko_audio_output_config& config, yokko_audio_output_status& status)
    {
        auto fail = [&](OSStatus error, uint32_t stage)
        {
            status.backend_error = error;
            status.backend_error_stage = stage;
            return YOKKO_AUDIO_BACKEND_UNAVAILABLE;
        };
        @autoreleasepool
        {
            AVAudioSession* session = [AVAudioSession sharedInstance];
            NSError* error = nil;
            if (![session setCategory:AVAudioSessionCategoryPlayback error:&error]) return fail((int)error.code, 1);
            const auto hz = impl->engine.sample_rate();
            [session setPreferredSampleRate:hz error:nullptr];
            [session setPreferredIOBufferDuration:(config.preferred_buffer_frames ? config.preferred_buffer_frames : 256)
                / static_cast<double>(hz) error:nullptr];
            if (![session setActive:YES error:&error]) return fail((int)error.code, 1);
            impl->active = true;
            mach_timebase_info_data_t base{};
            mach_timebase_info(&base);
            impl->nanos = static_cast<double>(base.numer) / base.denom;
            impl->latency = static_cast<uint32_t>(std::ceil((session.outputLatency + session.IOBufferDuration) * hz));
            AudioComponentDescription desc{kAudioUnitType_Output, kAudioUnitSubType_RemoteIO, kAudioUnitManufacturer_Apple, 0, 0};
            auto component = AudioComponentFindNext(nullptr, &desc);
            if (!component) return fail(kAudio_ParamError, 2);
            auto result = AudioComponentInstanceNew(component, &impl->unit);
            if (result != noErr) return fail(result, 2);
            AudioStreamBasicDescription format{};
            format.mSampleRate = hz;
            format.mFormatID = kAudioFormatLinearPCM;
            format.mFormatFlags = kAudioFormatFlagsNativeFloatPacked;
            format.mBytesPerFrame = format.mBytesPerPacket = 2 * sizeof(float);
            format.mFramesPerPacket = 1;
            format.mChannelsPerFrame = 2;
            format.mBitsPerChannel = 32;
            result = AudioUnitSetProperty(impl->unit, kAudioUnitProperty_StreamFormat, kAudioUnitScope_Input, 0, &format, sizeof(format));
            if (result != noErr) return fail(result, 3);
            AURenderCallbackStruct callback{Impl::fill, impl.get()};
            result = AudioUnitSetProperty(impl->unit, kAudioUnitProperty_SetRenderCallback, kAudioUnitScope_Input, 0, &callback, sizeof(callback));
            if (result == noErr) result = AudioUnitInitialize(impl->unit);
            if (result == noErr) result = AudioOutputUnitStart(impl->unit);
            if (result != noErr) return fail(result, 4);
            status.backend = YOKKO_AUDIO_BACKEND_MOBILE;
            status.channels = 2;
            status.sample_rate = hz;
            status.sample_format = YOKKO_AUDIO_SAMPLE_FLOAT32;
            status.period_frames = status.buffer_frames = static_cast<uint32_t>(std::ceil(session.IOBufferDuration * hz));
            status.latency_frames = impl->latency;
            status.is_active = 1;
            return YOKKO_AUDIO_OK;
        }
    }
}
