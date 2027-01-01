#include "mobile_output.hpp"
#include <aaudio/AAudio.h>
#include <algorithm>
#include <chrono>
#include <thread>

namespace yokko::audio
{
    struct MobileOutput::Impl
    {
        AudioEngine& engine;
        AAudioStream* stream = nullptr;
        std::atomic<bool> stopping{false};
        std::atomic<uint64_t> rendered{0};
        std::thread observer;
        RenderClock clock;
        explicit Impl(AudioEngine& owner) : engine(owner) {}
        ~Impl()
        {
            stopping.store(true, std::memory_order_release);
            if (observer.joinable()) observer.join();
            if (stream)
            {
                AAudioStream_requestStop(stream);
                AAudioStream_close(stream);
            }
        }

        static aaudio_data_callback_result_t fill(AAudioStream*, void* context, void* data, int32_t frames) noexcept
        {
            auto& out = *static_cast<Impl*>(context);
            if (frames <= 0 || !data || out.stopping.load(std::memory_order_acquire)) return AAUDIO_CALLBACK_RESULT_STOP;
            out.clock.render(out.engine, static_cast<float*>(data), static_cast<uint32_t>(frames));
            out.rendered.fetch_add(frames, std::memory_order_release);
            return AAUDIO_CALLBACK_RESULT_CONTINUE;
        }

        static void failed(AAudioStream*, void* context, aaudio_result_t error) noexcept
        {
            auto& out = *static_cast<Impl*>(context);
            if (!out.stopping.load(std::memory_order_acquire)) out.engine.report_output_failure(error, 5);
        }

        void observe() noexcept
        {
            int32_t drops = 0;
            while (!stopping.load(std::memory_order_acquire))
            {
                const auto submitted = static_cast<int64_t>(rendered.load(std::memory_order_acquire));
                int64_t frame = 0, nanos = 0;
                auto result = AAudioStream_getTimestamp(stream, CLOCK_MONOTONIC, &frame, &nanos);
                if (result != AAUDIO_OK || frame < 0 || nanos <= 0)
                {
                    // Older HALs may not publish timestamps. Never use decoder read-ahead.
                    frame = AAudioStream_getFramesRead(stream);
                    nanos = static_cast<int64_t>(device_time_100ns() * 100);
                }
                if (frame >= 0 && submitted > 0)
                {
                    const int64_t now = static_cast<int64_t>(device_time_100ns() * 100);
                    const auto elapsed = std::clamp<int64_t>(now - nanos, -100000000, 100000000);
                    const auto current = frame + elapsed * engine.sample_rate() / 1000000000LL;
                    const auto pending = std::clamp<int64_t>(AAudioStream_getFramesWritten(stream) - current, 0, submitted);
                    engine.report_presented_position(submitted - pending, static_cast<uint32_t>(pending), now / 100);
                }
                const auto xrun = AAudioStream_getXRunCount(stream);
                if (xrun > drops) { engine.report_callback_overload(); drops = xrun; }
                std::this_thread::sleep_for(std::chrono::milliseconds(7));
            }
        }
    };

    MobileOutput::MobileOutput(AudioEngine& owner) : impl(std::make_unique<Impl>(owner)) {}
    MobileOutput::~MobileOutput() = default;

    yokko_audio_result MobileOutput::open(const yokko_audio_output_config& config, yokko_audio_output_status& status)
    {
        auto fail = [&](int error, uint32_t stage)
        {
            status.backend_error = error;
            status.backend_error_stage = stage;
            return YOKKO_AUDIO_BACKEND_UNAVAILABLE;
        };
        AAudioStreamBuilder* builder = nullptr;
        auto result = AAudio_createStreamBuilder(&builder);
        if (result != AAUDIO_OK) return fail(result, 1);
        AAudioStreamBuilder_setDirection(builder, AAUDIO_DIRECTION_OUTPUT);
        AAudioStreamBuilder_setChannelCount(builder, 2);
        AAudioStreamBuilder_setFormat(builder, AAUDIO_FORMAT_PCM_FLOAT);
        AAudioStreamBuilder_setSampleRate(builder, static_cast<int32_t>(impl->engine.sample_rate()));
        AAudioStreamBuilder_setSharingMode(builder, AAUDIO_SHARING_MODE_SHARED);
        AAudioStreamBuilder_setPerformanceMode(builder, AAUDIO_PERFORMANCE_MODE_LOW_LATENCY);
        AAudioStreamBuilder_setDataCallback(builder, Impl::fill, impl.get());
        AAudioStreamBuilder_setErrorCallback(builder, Impl::failed, impl.get());
        result = AAudioStreamBuilder_openStream(builder, &impl->stream);
        AAudioStreamBuilder_delete(builder);
        if (result != AAUDIO_OK) return fail(result, 2);
        auto* stream = impl->stream;
        if (AAudioStream_getChannelCount(stream) != 2 || AAudioStream_getFormat(stream) != AAUDIO_FORMAT_PCM_FLOAT ||
            AAudioStream_getSampleRate(stream) != static_cast<int32_t>(impl->engine.sample_rate()))
            return fail(AAUDIO_ERROR_INVALID_FORMAT, 3);
        const int burst = std::max(1, AAudioStream_getFramesPerBurst(stream));
        const int target = config.preferred_buffer_frames ? static_cast<int>(config.preferred_buffer_frames) : 2 * burst;
        AAudioStream_setBufferSizeInFrames(stream, target);
        status.backend = YOKKO_AUDIO_BACKEND_MOBILE;
        status.channels = 2;
        status.sample_format = YOKKO_AUDIO_SAMPLE_FLOAT32;
        status.sample_rate = impl->engine.sample_rate();
        status.buffer_frames = std::max(1, AAudioStream_getBufferSizeInFrames(stream));
        status.period_frames = burst;
        status.latency_frames = status.buffer_frames;
        result = AAudioStream_requestStart(stream);
        if (result != AAUDIO_OK) return fail(result, 4);
        status.is_active = 1;
        impl->observer = std::thread([state = impl.get()] { state->observe(); });
        return YOKKO_AUDIO_OK;
    }
}
