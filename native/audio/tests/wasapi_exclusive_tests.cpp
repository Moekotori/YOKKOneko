#include "wasapi_cadence.hpp"
#include "wasapi_clock_watch.hpp"
#include "wasapi_mix_deadline.hpp"
#include "wasapi_pcm.hpp"
#include "yokko_audio.h"
#if defined(_WIN32)
#define NOMINMAX
#include "wasapi_format.hpp"
#endif

#include <array>
#include <cstdlib>
#include <iostream>

namespace
{
    void check(bool condition, const char* message)
    {
        if (condition) return;
        std::cerr << "FAILED: " << message << '\n';
        std::exit(1);
    }

    void check_running_clock()
    {
        using yokko::audio::WasapiClockWatch;
        WasapiClockWatch watch(3000);
        check(watch.observe(0, 1, 0) && watch.observe(144, 30'001, 3000), "accept first clock");
        check(!watch.observe(143, 40'001, 3000) && !watch.observe(288, 2, 3000) &&
              !watch.observe(0, 0, 3000), "reject stale positions without replacing the clock");
        check(!watch.expired() && watch.observe(720, 150'001, 3000), "recover after transient failure");
        for (unsigned i = 0; i < 19; ++i)
            check(watch.observe(720, 180'001 + i * 30'000, 3000), "briefly stationary");
        check(!watch.observe(720, 800'001, 3000) && watch.expired(), "frozen endpoint with active events");
        WasapiClockWatch long_block(30'000);
        for (int i = 0; i < 3; ++i) long_block.observe(0, 0, 30'000);
        check(!long_block.expired(), "allow longer hardware periods");
        long_block.observe(0, 0, 30'000);
        check(long_block.expired(), "missing clock on long blocks");
    }

    void check_mix_budget()
    {
        using Deadline = yokko::audio::WasapiMixDeadline;
        constexpr auto mode = Deadline::Mode::exclusive;
        for (auto period : {0u, 2000u, 2799u, 5001u, 10000u})
            check(!Deadline(period, mode).enabled(), "unverified periods refill immediately");
        Deadline d(3000, mode);
        for (int i = 0; i < 12; ++i)
            check(d.on_event(3000) == 0, "do not delay during exclusive warmup");
        for (auto delay : {500u, 1000u, 1500u, 1500u})
        {
            check(d.on_event(3000) == delay, "ramp and reserve at least half the exclusive period");
            d.completed(delay + 210, 40);
        }
        check(d.on_event(3200) == 1300 && d.on_event(3200) == 1100, "discount accumulated wake lateness");
        check(d.on_event(2000) == 0 && d.on_event(3000) == 0, "restart after unexpected notification");
        d.completed(2250, 40);
        check(!d.enabled(), "disable on late wake");
        Deadline expensive(5000, mode);
        for (int i = 0; i < 16; ++i) expensive.on_event(5000);
        expensive.completed(3350, 800);
        check(expensive.on_event(5000) == 1000, "back off for costly mixes");
        expensive.completed(1200, 1000);
        check(!expensive.enabled(), "disable for heavy load");
        Deadline coarse(3000, mode);
        for (int i = 0; i < 16; ++i) coarse.on_event(3000);
        coarse.completed(2150, 50);
        check(coarse.on_event(3000) == 1100, "compensate for a 600 us late timer");
        coarse.completed(1160, 50);
        check(coarse.on_event(3000) < 1150, "restore scheduling margin gradually");
    }

    void check_samples()
    {
        using yokko::audio::convert_wasapi_pcm;
        const float input[]{0.f, .5f, -.5f, 2.f, -2.f};
        std::array<uint8_t, 16> packed{};
        packed[15] = 0xa5;
        convert_wasapi_pcm(input, packed.data(), 5, YOKKO_AUDIO_SAMPLE_PCM24_PACKED);
        check(packed == std::array<uint8_t, 16>{0, 0, 0, 0, 0, 0x40, 0, 0, 0xc0,
            0xff, 0xff, 0x7f, 0, 0, 0x80, 0xa5}, "packed little-endian PCM and buffer boundary");
        int32_t wide[5]{};
        convert_wasapi_pcm(input, reinterpret_cast<uint8_t*>(wide), 5, YOKKO_AUDIO_SAMPLE_PCM24_IN_32);
        check(wide[1] == 0x40000000 && wide[2] == -0x40000000 && wide[3] == 0x7fffff00 &&
              wide[4] == INT32_MIN, "left aligned 24 in 32 PCM");
        convert_wasapi_pcm(input, reinterpret_cast<uint8_t*>(wide), 5, YOKKO_AUDIO_SAMPLE_PCM32);
        check(wide[3] == INT32_MAX && wide[4] == INT32_MIN, "32 bit saturation");
        int16_t pcm16[5]{};
        convert_wasapi_pcm(input, reinterpret_cast<uint8_t*>(pcm16), 5, YOKKO_AUDIO_SAMPLE_PCM16);
        check(pcm16[3] == INT16_MAX && pcm16[4] == INT16_MIN, "16 bit saturation");
    }

#if defined(_WIN32)
    void check_descriptors()
    {
        using yokko::audio::select_exclusive_format;
        WAVEFORMATEXTENSIBLE selected{};
        yokko_audio_sample_format type{};
        auto legacy = [](const WAVEFORMATEX& w) {
            return w.wFormatTag == WAVE_FORMAT_PCM && w.wBitsPerSample == 24 && w.cbSize == 0
                ? S_OK : AUDCLNT_E_UNSUPPORTED_FORMAT;
        };
        check(select_exclusive_format(48000, 2, selected, type, legacy) == S_OK &&
              type == YOKKO_AUDIO_SAMPLE_PCM24_PACKED && selected.Format.nBlockAlign == 6 &&
              selected.Format.nAvgBytesPerSec == 288000, "legacy-only packed PCM device");
        auto extensible = [](const WAVEFORMATEX& w) {
            return w.wFormatTag == WAVE_FORMAT_EXTENSIBLE && w.wBitsPerSample == 16
                ? S_OK : AUDCLNT_E_UNSUPPORTED_FORMAT;
        };
        check(select_exclusive_format(44100, 2, selected, type, extensible) == S_OK &&
              type == YOKKO_AUDIO_SAMPLE_PCM16 && selected.Format.nBlockAlign == 4 &&
              selected.Format.nSamplesPerSec == 44100, "retain 44.1 kHz stereo PCM");
        check(select_exclusive_format(48000, 2, selected, type,
              [](auto&) { return AUDCLNT_E_DEVICE_INVALIDATED; }) == AUDCLNT_E_DEVICE_INVALIDATED,
              "surface driver failure during format negotiation");
    }
#endif
}

void test_wasapi_exclusive()
{
    check_samples();
    check_mix_budget();
    check_running_clock();
#if defined(_WIN32)
    check_descriptors();
#endif
    using yokko::audio::WasapiCadence;
    check(WasapiCadence::within_budget(132, 44100, 5000), "44.1 kHz exclusive");
    check(WasapiCadence::within_budget(240, 48000, 5000), "period boundary");
    check(!WasapiCadence::within_budget(241, 48000, 5000), "period above limit");
    check(!WasapiCadence::within_budget(0, 48000, 5000), "zero period");
    check(!WasapiCadence::within_budget(0xffffffffu, 48000, 5000), "period overflow");

    WasapiCadence good(3000), grouped(3000), frozen(3000), reversed(3000), missing(3000), drift(3000);
    for (uint64_t n = 0; n <= WasapiCadence::intervals; ++n)
    {
        const auto time = n * 3000;
        const auto qpc = time * 10 + 1;
        const auto frame = n * 144;
        good.observe(time + 80 * (n % 2), frame, qpc);
        grouped.observe(n / 3 * 9000 + n % 3 * 50, frame, qpc);
        frozen.observe(time, 100, qpc);
        reversed.observe(time, n == 14 ? 0 : frame, qpc);
        missing.observe(time, frame, 0);
        drift.observe(time, frame, qpc * 2);
        if (n != WasapiCadence::intervals) check(!good.stable(), "insufficient observation");
    }
    check(good.stable() && good.clock_advances(48000), "stable callback and clock");
    check(!good.clock_advances(96000) && !good.clock_advances(0) && !drift.clock_advances(48000),
          "device and timestamp must advance at the measured rate");
    check(!grouped.stable(), "coalesced notifications despite valid nominal period");
    check(!frozen.clock_advances(48000) && !reversed.clock_advances(48000) && !missing.clock_advances(48000),
          "invalid position or timestamp");

    yokko_audio_engine* engine = nullptr;
    const yokko_audio_config cfg{sizeof(cfg), 48000, 2, 8, 0};
    check(yokko_audio_create(&cfg, &engine) == YOKKO_AUDIO_OK, "create test core");
    yokko_audio_output_config config{sizeof(config), YOKKO_AUDIO_BACKEND_WASAPI_EXCLUSIVE, nullptr, 0};
    yokko_audio_output_status status{};
    status.struct_size = sizeof(status);
    check(yokko_audio_open_wasapi_checked(engine, &config, &status, nullptr, 5000, 0)
        == YOKKO_AUDIO_INVALID_ARGUMENT, "reject missing cancellation event");
    config.preferred_buffer_frames = 128;
    check(yokko_audio_open_wasapi_checked(engine, &config, &status, &status, 5000, 0)
        == YOKKO_AUDIO_INVALID_ARGUMENT, "fixed buffer must bypass automatic validation");
    config.preferred_buffer_frames = 0;
    config.backend = YOKKO_AUDIO_BACKEND_WASAPI_SHARED;
    check(yokko_audio_open_wasapi_checked(engine, &config, &status, &status, 5000, 0)
        == YOKKO_AUDIO_INVALID_ARGUMENT, "never open shared through the exclusive check");
    yokko_audio_destroy(engine);
}
