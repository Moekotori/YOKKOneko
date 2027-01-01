#pragma once
#include "audio_engine.hpp"
#include <ctime>

namespace yokko::audio
{
    inline uint64_t device_time_100ns() noexcept
    {
#ifdef __APPLE__
        return clock_gettime_nsec_np(CLOCK_UPTIME_RAW) / 100;
#else
        timespec now{};
        if (clock_gettime(CLOCK_MONOTONIC, &now) != 0) return 0;
        return static_cast<uint64_t>(now.tv_sec) * 10000000ULL + now.tv_nsec / 100;
#endif
    }

    // The callback never enters managed code. Device shutdown drains active callbacks
    // before the PCM ring and sample bank are released by the engine.
    class MobileOutput
    {
    public:
        explicit MobileOutput(AudioEngine& owner);
        ~MobileOutput();
        yokko_audio_result open(const yokko_audio_output_config&, yokko_audio_output_status&);
    private:
        struct Impl;
        std::unique_ptr<Impl> impl;
    };

    struct RenderClock
    {
        uint64_t last = 0;
        void render(AudioEngine& engine, float* output, uint32_t frames) noexcept
        {
            uint64_t begin = device_time_100ns();
            uint32_t rendered = 0;
            engine.render(output, frames, rendered);
            engine.report_callback_timing(static_cast<uint32_t>((device_time_100ns() - begin) / 10),
                static_cast<uint32_t>(frames * 1000000ULL / engine.sample_rate()),
                last && begin > last ? static_cast<uint32_t>((begin - last) / 10) : 0);
            last = begin;
        }
    };
}
