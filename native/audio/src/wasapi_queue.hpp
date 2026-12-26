#pragma once

#include <algorithm>
#include <cstdint>
#include <limits>

namespace yokko::audio
{
    // IAudioClient3 reports the current engine period in *mix* frames, while
    // GetCurrentPadding and the render client operate in the stream format.
    constexpr uint32_t shared_stream_period(
        uint32_t frames, uint32_t mix_rate, uint32_t stream_rate) noexcept
    {
        if (mix_rate == 0) return 0;
        const auto scaled = (uint64_t{frames} * stream_rate + mix_rate / 2) / mix_rate;
        return scaled > std::numeric_limits<uint32_t>::max() ? 0 : static_cast<uint32_t>(scaled);
    }

    // WASAPI capacity can exceed two periods. Keep one render period in
    // reserve plus a guard, and fall back to full capacity on low padding.
    class WasapiQueue
    {
    public:
        enum class Mode { full, explicit_period, converted };

        WasapiQueue(uint32_t capacity, uint32_t period, uint32_t rate, Mode mode) noexcept
            : capacity_(capacity), period_(period), rate_(rate), target_(capacity),
              allow_startup_drain_(mode == Mode::explicit_period)
        {
            if (mode != Mode::full && rate > 0 && period > 0 && period < capacity)
            {
                // Short periods keep their quarter-period guard. At longer
                // periods a native stream needs no more than 1 ms extra.
                // A converter can consume additional frames on startup.
                const auto extra = mode == Mode::explicit_period
                    ? std::min((period + 3) / 4, (rate + 999) / 1000)
                    : std::max((period + 1) / 2, (rate + 499) / 500);
                const auto guard = std::min(capacity - period, extra);
                target_ = period + guard;
                // First timed wake. Reduce further only after verifying that
                // the endpoint really consumes exactly one period per wake.
                const auto steady = mode == Mode::explicit_period
                    ? (rate + 3999) / 4000 : (rate + 999) / 1000;
                steady_target_ = period + std::min(guard, steady);
                const auto tight = mode == Mode::explicit_period
                    ? std::max(3u, (rate + 15999) / 16000) : (rate + 3999) / 4000;
                tight_target_ = period + std::min({guard, steady, tight});
            }
            startup_target_ = target_;
        }

        uint32_t target() const noexcept { return target_; }
        bool full() const noexcept { return target_ == capacity_; }
        bool restored() const noexcept { return full() && !checking_startup_; }

        // After a successful refill, rendered - target is the end of the
        // audio already taken by the system mixer. Project that boundary
        // onto QPC. It bounds the wait at the *next* notification, which
        // can arrive well after the mixer started the current device pass.
        uint64_t mixer_boundary_100ns(uint64_t rendered, uint64_t presented, uint64_t stamp) const noexcept
        {
            if (full() || !presented || !stamp || rendered <= target_ || rendered - target_ <= presented)
                return 0;
            const auto lead = rendered - target_ - presented;
            if (lead > 3ull * period_) return 0;
            const auto duration = lead * 10'000'000 / rate_;
            if (stamp > std::numeric_limits<uint64_t>::max() - duration) return 0;
            return stamp + duration;
        }

        uint32_t frames_to_write(uint32_t padding, bool paced = false) noexcept
        {
            if (!primed_)
                primed_ = true;
            else if (checking_startup_)
            {
                // Some endpoints take the entire priming packet on Start.
                // Keep full capacity while proving the next four pulls are
                // exact. Never discard audio that the client still holds.
                if (padding != capacity_ - period_) checking_startup_ = 0;
                else if (--checking_startup_ == 0)
                    target_ = std::max(padding, startup_target_);
            }
            else if (!full())
            {
                // Compare against the previous fill. After startup a lost
                // guard or a whole unconsumed packet permanently ends pacing.
                const auto expected = target_ - period_;
                if (padding <= expected / 2 || (paced && padding >= period_ && padding > expected))
                {
                    if (allow_startup_drain_ && padding == 0 && !paced) checking_startup_ = 4;
                    target_ = capacity_;
                }
                else
                {
                    if (!paced || padding != expected) exact_wakes_ = 0;
                    else if (exact_wakes_ < 4) ++exact_wakes_;
                    const auto desired = !paced ? startup_target_
                        : exact_wakes_ == 4 ? tight_target_ : steady_target_;
                    target_ = std::clamp(padding, desired, capacity_);
                }
                allow_startup_drain_ = false;
            }
            return padding < target_ ? target_ - padding : 0;
        }

    private:
        uint32_t capacity_;
        uint32_t period_;
        uint32_t rate_;
        uint32_t target_;
        uint32_t startup_target_;
        uint32_t steady_target_ = 0;
        uint32_t tight_target_ = 0, exact_wakes_ = 0;
        uint32_t checking_startup_ = 0;
        bool allow_startup_drain_;
        bool primed_ = false;
    };
}
