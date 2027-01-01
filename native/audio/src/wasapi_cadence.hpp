#pragma once

#include <cstdint>
#include <cmath>

namespace yokko::audio
{
    // Count actual intervals. Some USB drivers report a 3 ms period yet
    // signal several buffers together every 10 ms. Counts alone miss that.
    class WasapiCadence
    {
    public:
        static constexpr unsigned intervals = 20;

        explicit WasapiCadence(uint32_t period_us) noexcept : period_(period_us) {}

        static bool within_budget(uint32_t frames, uint32_t rate, uint32_t limit_us) noexcept
        {
            return frames != 0 && uint64_t{frames} * 1'000'000 <= uint64_t{rate} * limit_us;
        }

        void observe(uint64_t time_us, uint64_t position, uint64_t qpc_100ns) noexcept
        {
            if (count_ == 0) first_ = time_us;
            else
            {
                const auto dt = time_us - previous_;
                if (dt * 2 >= period_ * 3 || dt * 2 < period_)
                    ++irregular_;
            }
            previous_ = time_us;
            ++count_;
            if (qpc_100ns != 0)
            {
                if (qpc_ == 0)
                {
                    clock_start_ = time_us;
                    first_position_ = position;
                    first_qpc_ = qpc_100ns;
                }
                clock_end_ = time_us;
                if (qpc_ != 0 && (position < position_ || qpc_100ns < qpc_))
                    regressed_ = true;
                if (qpc_ != 0 && position > position_ && qpc_100ns > qpc_)
                    ++advances_;
                position_ = position;
                qpc_ = qpc_100ns;
            }
        }

        bool stable() const noexcept
        {
            if (period_ == 0 || count_ != intervals + 1 || irregular_ >= 3) return false;
            const auto duration = previous_ - first_;
            const auto expected = period_ * intervals;
            return duration >= expected - period_ * 2 && duration <= expected + period_ * 2;
        }

        bool clock_advances(uint64_t frequency) const noexcept
        {
            if (frequency == 0 || regressed_ || advances_ < intervals / 2) return false;
            // A counter can increase at the wrong rate. Check elapsed time on
            // the device and its QPC timestamps against the observed events.
            const auto elapsed = static_cast<double>(clock_end_ - clock_start_);
            const auto device = static_cast<double>(position_ - first_position_) * 1'000'000.0 / frequency;
            const auto qpc = static_cast<double>(qpc_ - first_qpc_) / 10;
            const auto tolerance = 2.0 * period_;
            return std::abs(elapsed - device) <= tolerance && std::abs(elapsed - qpc) <= tolerance;
        }

    private:
        uint64_t period_, first_ = 0, previous_ = 0, position_ = 0, qpc_ = 0;
        uint64_t clock_start_ = 0, clock_end_ = 0, first_position_ = 0, first_qpc_ = 0;
        unsigned count_ = 0, irregular_ = 0, advances_ = 0;
        bool regressed_ = false;
    };
}
