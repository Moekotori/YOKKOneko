#pragma once

#include <algorithm>
#include <cstdint>

namespace yokko::audio
{
    // A disconnected endpoint may keep signalling even when its hardware clock
    // is gone. One stale observation is recoverable. Never re-anchor input to
    // a regressing clock, or let an indefinitely frozen clock run the judge.
    class WasapiClockWatch
    {
    public:
        explicit WasapiClockWatch(uint32_t period_us) noexcept
            : limit_us_(std::max<uint64_t>(60'000, uint64_t{period_us} * 4)) {}

        bool observe(uint64_t position, uint64_t qpc, uint32_t interval_us) noexcept
        {
            const bool valid = qpc > timestamp_ && position >= position_;
            if (valid && position > position_) stale_us_ = 0;
            else stale_us_ += interval_us;
            if (!valid || expired()) return false;
            timestamp_ = qpc;
            position_ = position;
            return true;
        }

        bool expired() const noexcept { return stale_us_ >= limit_us_; }

    private:
        const uint64_t limit_us_;
        uint64_t position_ = 0, timestamp_ = 0, stale_us_ = 0;
    };
}
