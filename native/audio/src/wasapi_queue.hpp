#pragma once

#include <algorithm>
#include <cstdint>

namespace yokko::audio
{
    // The capacity returned by WASAPI may exceed two engine periods.
    // An explicit-period shared stream can leave the excess unwritten so
    // newly triggered samples are mixed nearer the presentation cursor.
    class WasapiQueue
    {
    public:
        WasapiQueue(uint32_t capacity, uint32_t period, bool low_latency) noexcept
            : capacity_(capacity), target_(capacity)
        {
            if (low_latency && period > 0 && period < capacity)
            {
                const auto guard = std::min(capacity - period, (period + 3) / 4);
                target_ = period + guard;
                low_watermark_ = guard / 2;
            }
        }

        uint32_t target() const noexcept { return target_; }

        uint32_t frames_to_write(uint32_t padding) noexcept
        {
            // The first fill is always empty. If half the guard is lost keep
            // the full safety margin for the rest of the stream, without
            // stopping the driver, skipping samples or resetting its clock.
            if (primed_ && padding <= low_watermark_)
                target_ = capacity_;
            primed_ = true;
            return padding < target_ ? target_ - padding : 0;
        }

    private:
        uint32_t capacity_;
        uint32_t target_;
        uint32_t low_watermark_ = 0;
        bool primed_ = false;
    };
}
