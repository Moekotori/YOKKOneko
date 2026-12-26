#pragma once

#include <algorithm>
#include <cstdint>

namespace yokko::audio
{
    // Times are microseconds. Mix as late as the observed cadence permits,
    // before obtaining a buffer. Exclusive mode has no extra queue to absorb
    // a late wake, so keep at least half of a stable period in reserve.
    class WasapiMixDeadline
    {
    public:
        enum class Mode { shared, shared_native, exclusive };
        explicit WasapiMixDeadline(uint32_t period, Mode mode = Mode::shared) noexcept
            : exclusive_(mode == Mode::exclusive),
              native_shared_(mode == Mode::shared_native),
              period_(exclusive_ ? (period >= 2800 && period <= 5000 ? period : 0)
                                 : (period >= 6000 && period <= 12000 ? period : 0))
        {
        }

        bool enabled() const noexcept { return period_ != 0; }
        void disable() noexcept { period_ = 0; }

        // Windows can quantize an otherwise stable timer by half a millisecond.
        // Only refine early wakes at the tightest native deadline. Budget
        // at most 2.5% of one period and leave separate time for mixing.
        uint32_t early_wake_us(uint32_t elapsed) const noexcept
        {
            if (!enabled() || !native_shared_ || !active_us_ || guarded_ || paced_ < 8 || !delay_
                || period_ - delay_ - lag_ > 900 || elapsed < delay_) return 0;
            const auto budget = std::max(250u, jitter_ * 2) + work_ * 3;
            const auto window = period_ - lag_;
            if (elapsed >= window || window - elapsed <= budget) return 0;
            return std::min({250u, period_ / 40, window - elapsed - budget});
        }

        uint32_t on_event(uint32_t interval, uint32_t mixer_window = 0, uint64_t sample_triggers = 0) noexcept
        {
            if (!enabled()) return 0;
            // Preloaded menu sounds alone should never keep a CPU busy.
            if (native_shared_)
            {
                active_us_ = sample_triggers != triggers_ ? 250'000u
                    : active_us_ - std::min(active_us_, interval);
                triggers_ = sample_triggers;
            }
            const auto error = interval > period_ ? interval - period_ : period_ - interval;
            if (error > period_ / (exclusive_ ? 8 : 5))
            {
                stable_ = delay_ = lag_ = paced_ = 0;
                return 0;
            }
            jitter_ = std::max(error, jitter_ * 7 / 8);
            // Shared mode can notify at a fixed offset into each period.
            // The endpoint clock can shorten the wait, never extend it.
            if (exclusive_)
                lag_ = std::clamp(lag_ + interval, period_, 2 * period_) - period_;
            else
                lag_ = period_ - std::min(period_, mixer_window);
            if (stable_ < (exclusive_ ? 12u : 3u))
            {
                ++stable_;
                return 0;
            }
            // Leave room for an early next event, timer overshoot and mixing.
            const auto reserve = exclusive_
                ? std::max({1500u, (period_ + 1) / 2, 800u + jitter_ * 2 + work_ * 4}) + lag_ + wake_guard_
                : shared_reserve();
            // Ease into the later deadline so the initial transition cannot
            // create a double-length gap between successive mixes.
            delay_ = std::min(delay_ + period_ / (exclusive_ ? 6 : 4), period_ - std::min(period_, reserve));
            if (!delay_) paced_ = 0;
            return delay_;
        }

        void completed(uint32_t since_event, uint32_t work) noexcept
        {
            if (!enabled()) return;
            const auto margin = exclusive_ ? std::max(750u, period_ / 5) : 0u;
            if (since_event >= period_ - margin || work >= period_ / (exclusive_ ? 5 : 3))
            {
                disable();
                return;
            }
            if (delay_ != 0)
            {
                // Measure wake overshoot separately from actual mixing work.
                const auto nominal = delay_ + work + (exclusive_ ? 200u : 0u);
                const auto late = since_event > nominal ? since_event - nominal : 0;
                wake_guard_ = std::max(late, wake_guard_ * 31 / 32);
                if (!exclusive_)
                {
                    // A close wake restarts the ramp. If the clock estimate
                    // was nearly exhausted, keep a wider guard thereafter.
                    // Actual packet loss is handled separately by the queue.
                    const auto remaining = period_ - std::min(period_, since_event + lag_);
                    if (remaining <= (native_shared_ ? 100u : 300u))
                        guarded_ = true;
                    if (remaining <= (native_shared_ ? 160u : 450u))
                        paced_ = 0;
                    else if (paced_ < 8) ++paced_;
                }
            }
            work_ = std::max(work, work_ * 7 / 8);
        }

    private:
        uint32_t shared_reserve() const noexcept
        {
            // Allow at least half a millisecond of timer quantization even
            // if every observed wake was precise. A resampler needs more
            // margin. Never cap a measured risk at the startup reserve.
            const auto observed = std::max(native_shared_ ? 200u : 650u, jitter_ * 2)
                + std::max(500u, wake_guard_) + work_ * 3;
            const auto saved = paced_ <= 4 ? 0u : (paced_ - 4) * 400;
            const auto floor = guarded_ ? 1600u : (native_shared_ ? 750u : 1200u);
            return std::max({2000u - saved, floor, observed}) + lag_;
        }

        const bool exclusive_;
        const bool native_shared_;
        bool guarded_ = false;
        uint32_t period_;
        uint64_t triggers_ = 0;
        uint32_t active_us_ = 0;
        uint32_t paced_ = 0;
        uint32_t stable_ = 0, delay_ = 0, jitter_ = 0, work_ = 0, lag_ = 0, wake_guard_ = 0;
    };
}
