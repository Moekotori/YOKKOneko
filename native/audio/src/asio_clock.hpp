#pragma once

#include <cstdint>

namespace yokko::audio
{
    // Some drivers expose a free-running hardware counter, others reset at
    // start or omit positions. Keep all three on the current stream timeline.
    class AsioClock
    {
    public:
        uint64_t advance(bool valid, uint64_t raw, uint32_t frames) noexcept
        {
            if (started_)
                submitted_ += frames;
            if (valid && previous_valid_ && raw > previous_raw_
                && raw - previous_raw_ <= frames * 2ull)
                position_ += raw - previous_raw_;
            else if (started_)
                position_ += frames;
            // A stale counter followed by a catch-up report must not
            // count the same buffer twice or outrun submitted samples.
            if (position_ > submitted_)
                position_ = submitted_;
            previous_raw_ = raw;
            previous_valid_ = valid;
            started_ = true;
            return position_;
        }

    private:
        bool started_ = false;
        bool previous_valid_ = false;
        uint64_t previous_raw_ = 0;
        uint64_t position_ = 0;
        uint64_t submitted_ = 0;
    };
}
