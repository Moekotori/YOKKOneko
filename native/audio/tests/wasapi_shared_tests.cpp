#include "wasapi_mix_deadline.hpp"
#include "wasapi_queue.hpp"
#include "yokko_audio.h"

#include <cstdlib>
#include <iostream>

namespace
{
    void require(bool condition, const char* message)
    {
        if (condition) return;
        std::cerr << "FAILED: " << message << '\n';
        std::exit(1);
    }

    void test_shared_queue()
    {
        using yokko::audio::shared_stream_period;
        require(shared_stream_period(441, 44100, 48000) == 480, "shared period follows stream units");
        require(shared_stream_period(128, 48000, 44100) == 118, "nearest whole stream frame");
        require(shared_stream_period(441, 44100, 44100) == 441, "no conversion at mix rate");
        require(shared_stream_period(441, 0, 48000) == 0, "invalid mix format uses device fallback");
        require(shared_stream_period(0xffffffffu, 1, 48000) == 0, "invalid period does not wrap");
        require(yokko_audio_get_wasapi_mix_rate(nullptr, nullptr) == YOKKO_AUDIO_INVALID_ARGUMENT,
                "reject missing sample rate destination");
        using Queue = yokko::audio::WasapiQueue;
        using Mode = Queue::Mode;
        Queue automatic(844, 384, 48000, Mode::explicit_period);
        require(automatic.frames_to_write(0) == 432, "low latency prime");
        require(automatic.frames_to_write(48) == 384, "one shared period");
        require(automatic.frames_to_write(600) == 0, "no overfill");
        require(automatic.frames_to_write(0) == 844, "restore on starvation");
        require(automatic.frames_to_write(460) == 384, "keep restored margin");
        Queue low(844, 384, 48000, Mode::explicit_period);
        low.frames_to_write(0);
        require(low.frames_to_write(24) == 820 && low.target() == 844, "restore before starvation");
        Queue manual(844, 384, 48000, Mode::full);
        require(manual.frames_to_write(0) == 844, "manual capacity");
        Queue small(400, 384, 48000, Mode::explicit_period);
        require(small.target() == 400, "capacity limit");
        Queue fast(320, 128, 48000, Mode::explicit_period);
        require(fast.target() == 160, "preserve margin for short periods");
        Queue converted(1124, 480, 48000, Mode::converted);
        require(converted.frames_to_write(0) == 720 && converted.frames_to_write(240) == 480,
                "shared conversion retains half a period of margin");
        require(converted.frames_to_write(119) == 1005 && converted.target() == 1124,
                "restore converter margin before starvation");
        require(Queue(1124, 0, 48000, Mode::converted).target() == 1124, "unknown period keeps full buffer");
        Queue native(970, 441, 44100, Mode::explicit_period);
        require(native.frames_to_write(0, true) == 486 && native.frames_to_write(45, true) == 408,
                "reduce padding only after startup, never discard submitted frames");
        require(native.target() == 453 && native.frames_to_write(12, true) == 441 && !native.full(),
                "paced native queue keeps one period and a quarter millisecond guard");
        require(native.frames_to_write(12) == 474 && native.target() == 486,
                "cadence loss restores startup margin against the old watermark");
        require(native.frames_to_write(22, true) == 948 && native.full(), "check padding before shrinking");
        require(native.frames_to_write(529, true) == 441 && native.full(), "full capacity after low padding is sticky");
        Queue resampled(1124, 480, 48000, Mode::converted);
        require(resampled.frames_to_write(0) == 720 && resampled.frames_to_write(206) == 514,
                "preserve rate converter priming headroom");
        require(resampled.frames_to_write(240, true) == 288 && resampled.frames_to_write(48, true) == 480,
                "steady converter retains one millisecond");
        require(resampled.frames_to_write(24, true) == 1100 && resampled.full(), "protect resampler after loss");
        require(manual.frames_to_write(460, true) == 384 && manual.full(), "never shrink an explicit buffer");
    }

    void test_precise_padding()
    {
        using Queue = yokko::audio::WasapiQueue;
        Queue q(970, 441, 44100, Queue::Mode::explicit_period);
        q.frames_to_write(0);
        q.frames_to_write(45, true);
        for (int i = 0; i < 2; ++i)
            require(q.frames_to_write(12, true) == 441 && q.target() == 453, "observe actual pulls");
        require(q.frames_to_write(12, true) == 432 && q.target() == 444, "shrink on fourth exact pull");
        require(q.frames_to_write(3, true) == 441, "preserve the whole render period");
        auto low = q;
        require(low.frames_to_write(1, true) == 969 && low.full(), "protect the smaller watermark");
        auto skipped = q;
        require(skipped.frames_to_write(441, true) == 529 && skipped.full(),
                "detect an entire unconsumed packet even with regular notifications");
        require(q.frames_to_write(2, true) == 451 && q.target() == 453, "unexpected pull widens the guard");
        for (int i = 0; i < 3; ++i)
            require(q.frames_to_write(12, true) == 441 && q.target() == 453, "require four new exact pulls");
        require(q.frames_to_write(12, false) == 474 && q.target() == 486, "unpaced refill restores startup guard");

        Queue converted(1124, 480, 48000, Queue::Mode::converted);
        converted.frames_to_write(0);
        converted.frames_to_write(206);
        converted.frames_to_write(240, true);
        for (int i = 0; i < 3; ++i) converted.frames_to_write(48, true);
        require(converted.target() == 492 && converted.frames_to_write(12, true) == 480,
                "steady resampler keeps a quarter millisecond");
        require(converted.frames_to_write(11, true) == 517 && converted.target() == 528,
                "variable pulls restore the resampler guard");
        require(converted.frames_to_write(24, true) == 1100 && converted.full(),
                "restore when a converter consumes the guard");
    }

    void test_startup_drain()
    {
        using Queue = yokko::audio::WasapiQueue;
        Queue q(1056, 480, 48000, Queue::Mode::explicit_period);
        require(q.frames_to_write(0) == 528 && q.frames_to_write(0) == 1056,
                "an endpoint can consume the whole priming packet");
        require(q.full() && !q.restored(), "hold capacity while checking the initial drain");
        auto irregular = q;
        require(irregular.frames_to_write(575) == 481 && irregular.restored(), "unstable start keeps capacity");
        for (int i = 0; i < 3; ++i)
            require(q.frames_to_write(576) == 480 && q.full(), "observe complete pulls at full margin");
        require(q.frames_to_write(576) == 0 && q.target() == 576, "let existing PCM drain without a rewrite");
        require(q.frames_to_write(96, true) == 396 && q.target() == 492, "resume timed refills once proven");
        require(q.frames_to_write(0) == 1056 && q.restored(), "never retry a later starvation");
        for (int i = 0; i < 8; ++i)
            require(q.frames_to_write(576, true) == 480 && q.restored(), "late restoration is permanent");
        Queue converted(1124, 480, 48000, Queue::Mode::converted);
        converted.frames_to_write(0);
        require(converted.frames_to_write(0) == 1124 && converted.restored(), "no converter startup retry");
    }

    void test_mixer_boundary()
    {
        using Queue = yokko::audio::WasapiQueue;
        Queue q(844, 384, 48000, Queue::Mode::explicit_period);
        uint64_t rendered = q.frames_to_write(0);
        rendered += q.frames_to_write(48);
        require(q.mixer_boundary_100ns(rendered, 0, 100) == 0, "ignore unstarted endpoint clock");
        rendered += q.frames_to_write(48);
        // At the second 8 ms event the device is already 1 ms into playback.
        // Its next event comes 8 ms later, leaving only 7 ms of safe time.
        constexpr uint64_t stamp = 30'000'000'000;
        require(q.mixer_boundary_100ns(rendered, 48, stamp) == stamp + 150'000, "account for device phase");
        rendered += q.frames_to_write(48, true);
        require(q.mixer_boundary_100ns(rendered, 432, stamp) == stamp + 150'000,
                "the next boundary is independent of a queue resize");
        require(q.mixer_boundary_100ns(rendered, 432, 0) == 0 &&
                q.mixer_boundary_100ns(rendered, rendered, stamp) == 0 &&
                q.mixer_boundary_100ns(0, 1, stamp) == 0 &&
                q.mixer_boundary_100ns(rendered, 432, UINT64_MAX) == 0 &&
                q.mixer_boundary_100ns(99999, 1, stamp) == 0, "ignore implausible correlations");
        const auto offset = uint64_t{1} << 36;
        require(q.mixer_boundary_100ns(rendered + offset, 432 + offset, stamp) == stamp + 150'000,
                "calculate from a frame difference before scaling");
        q.frames_to_write(0);
        require(q.mixer_boundary_100ns(rendered, 10, stamp) == 0, "restored capacity disables timing");
    }

    using Deadline = yokko::audio::WasapiMixDeadline;

    void test_shared_mix_deadline()
    {
        for (uint32_t period : {0u, 3000u, 5999u, 12001u, 0xffffffffu})
            require(!Deadline(period).enabled(), "unknown, short or very long periods refill immediately");
        Deadline d(10000);
        require(d.on_event(0) == 0, "first shared notification refills immediately");
        for (int i = 0; i < 3; ++i)
            require(d.on_event(10000, 10000) == 0, "require stable notification cadence");
        for (uint32_t expected : {2500u, 5000u, 7500u, 8000u, 8000u})
        {
            require(d.on_event(10000, 10000) == expected, "ramp with two milliseconds of headroom");
            d.completed(expected + 300, 50);
        }
        require(d.on_event(9000, 10000) < 8000, "reserve time for early notifications");
        require(d.on_event(12100, 10000) == 0 && d.on_event(10000, 10000) == 0, "reacquire after stall");
        require(d.on_event(0xffffffffu, 10000) == 0, "outlier does not wrap");
        d.completed(10000, 10);
        require(!d.enabled() && d.on_event(10000, 10000) == 0, "stop after a missed deadline");
        Deadline busy(8000);
        for (int i = 0; i < 6; ++i) busy.on_event(8000, 8000);
        require(busy.on_event(8000, 8000) == 6000, "eight millisecond device deadline");
        busy.completed(7000, 1000);
        require(busy.on_event(8000, 8000) < 4000, "expensive mixes need an earlier wake");
        busy.completed(3000, 3000);
        require(!busy.enabled(), "unsafe work budget disables timer");
        Deadline restored(10000);
        restored.disable();
        for (int i = 0; i < 8; ++i)
            require(restored.on_event(10000, 10000) == 0, "restored queue keeps immediate scheduling");
    }

    void test_native_shared_mix_deadline()
    {
        for (uint32_t period : {6000u, 8000u, 10000u, 12000u})
        {
            Deadline native(period, Deadline::Mode::shared_native), converted(period);
            for (int i = 0; i < 3; ++i)
                require(native.on_event(period, period) == 0, "observe before scheduling a native timer");
            for (int i = 0; i < 16; ++i)
            {
                const auto delay = native.on_event(period, period);
                require(delay > 0 && delay <= period - (i <= 4 ? 2000u : 750u),
                        "measure wake costs before tightening");
                native.completed(delay + 120, 15);
                const auto resampled = converted.on_event(period, period);
                require(resampled <= period - 1200, "keep the resampler reserve");
                converted.completed(resampled + 120, 15);
            }
            require(native.on_event(period, period * 2) == period - 750, "never wait beyond one period");
            require(native.on_event(period, period - 1000) == period - 1750,
                    "constant late notifications must shorten the deadline even at zero jitter");
            auto close = native;
            close.completed(period - 1150, 15);
            require(close.on_event(period, period - 1000) == period - 3000, "restart ramp after a close wake");
            auto guarded = native;
            guarded.completed(period - 1100, 15);
            for (int i = 0; i < 32; ++i)
            {
                const auto delay = guarded.on_event(period, period - 1000);
                require(delay > 0 && delay <= period - 2600, "near misses retain a wider reserve");
                guarded.completed(delay + 150, 15);
                const auto recovery = close.on_event(period, period - 1000);
                close.completed(recovery + 150, 15);
            }
            require(close.on_event(period, period - 1000) == period - 1750, "a soft warning can recover");
            require(native.on_event(period, 0) == 0, "no delayed fill on missing clock");
            require(native.on_event(period, 500) == 0, "too little time for a safe timer");
            require(native.on_event(0, period) == 0, "reset on a batched notification");
            for (int i = 0; i < 8; ++i)
            {
                const auto delay = native.on_event(period, period);
                require(delay <= period - 2000, "require a fresh set of stable wakes");
                native.completed(delay + 120, 15);
            }
        }
    }

    void test_early_wake_budget()
    {
        for (auto mode : {Deadline::Mode::shared_native, Deadline::Mode::shared, Deadline::Mode::exclusive})
        {
            const uint32_t period = mode == Deadline::Mode::exclusive ? 4000u : 8000u;
            Deadline d(period, mode);
            for (int i = 0; i < 20; ++i)
            {
                const auto delay = d.on_event(period, period);
                require(!d.early_wake_us(delay + 50), "preloaded samples do not cause idle polling");
                d.completed(delay + 120, 15);
            }
            const auto delay = d.on_event(period, period, 1);
            if (mode != Deadline::Mode::shared_native)
            {
                require(!d.early_wake_us(delay + 50), "only refine native shared waits");
                continue;
            }
            require(d.early_wake_us(delay + 50) == 200, "bound refinement to one fortieth of a period");
            require(d.early_wake_us(period - 320) == 25 && !d.early_wake_us(period - 290),
                    "protect observed work and time remaining");
            for (int i = 0; i < 32; ++i) d.on_event(period, period, 1);
            require(!d.early_wake_us(delay + 50), "stop refinement during long rests");
            d.on_event(period, period, 2);
            require(d.early_wake_us(delay + 50) > 0, "resume after new triggers");
            d.completed(period - 90, 15);
            require(!d.early_wake_us(delay + 50), "no refinement on a guarded stream");
        }
    }
}

void test_wasapi_shared()
{
    test_shared_queue();
    test_precise_padding();
    test_startup_drain();
    test_mixer_boundary();
    test_shared_mix_deadline();
    test_native_shared_mix_deadline();
    test_early_wake_budget();
}
