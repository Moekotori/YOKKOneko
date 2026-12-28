#pragma once

#include <algorithm>
#include <array>
#include <atomic>
#include <cmath>
#include <cstdint>

namespace yokko::audio
{
    // Single control word per block. All filter and ramp state belongs to render().
    class OutputEqualizer
    {
        static constexpr int limit = 12;
        static constexpr uint32_t flat = 0x0c0c0c;
        static_assert(std::atomic<uint32_t>::is_always_lock_free);
        struct Channel { float low{}, upper{}; };
        using Gains = std::array<float, 3>;

        static float crossover(float hz, uint32_t rate) noexcept
        {
            const float k = std::tan(3.14159265f * std::min(hz / rate, 0.45f));
            return k / (1.0f + k);
        }

        // Bilinear one-pole low pass. Suppress denormals on long silent breaks.
        static float low_pass(float sample, float coefficient, float& state) noexcept
        {
            const float step = (sample - state) * coefficient;
            const float output = state + step;
            state = output + step;
            if (std::abs(state) < 1e-20f) state = 0;
            return output;
        }

    public:
        explicit OutputEqualizer(uint32_t rate) noexcept
            : low_(crossover(250, rate)), upper_(crossover(4000, rate)),
              ramp_(std::max(1u, rate / 100))
        {
            for (int db = -limit; db <= limit; ++db)
                gain_[db + limit] = std::pow(10.0f, db / 20.0f);
        }

        bool set(int bass, int mid, int treble) noexcept
        {
            for (int db : {bass, mid, treble})
                if (db < -limit || db > limit) return false;
            requested_.store((bass + limit) | ((mid + limit) << 8) | ((treble + limit) << 16),
                             std::memory_order_relaxed);
            return true;
        }

        void reset() noexcept
        {
            filters_ = {};
            first_ = true;
            remaining_ = 0;
        }

        void apply(float* pcm, uint32_t frames, uint32_t channels) noexcept
        {
            const auto setting = requested_.load(std::memory_order_relaxed);
            if (first_ || active_ != setting)
            {
                active_ = setting;
                for (int i = 0; i < 3; ++i)
                {
                    target_[i] = gain_[(setting >> (8 * i)) & 255];
                    delta_[i] = (target_[i] - current_[i]) / ramp_;
                }
                remaining_ = first_ ? 0 : ramp_;
                if (first_) current_ = target_;
                first_ = false;
            }
            if (active_ == flat && !remaining_) return;

            for (uint32_t frame = 0; frame < frames; ++frame)
            {
                if (remaining_)
                {
                    for (int i = 0; i < 3; ++i) current_[i] += delta_[i];
                    if (--remaining_ == 0)
                    {
                        current_ = target_;
                        if (active_ == flat)
                        {
                            filters_ = {};
                            return;
                        }
                    }
                }
                for (uint32_t c = 0; c < channels; ++c, ++pcm)
                {
                    auto& state = filters_[c];
                    const float input = std::isfinite(*pcm) ? *pcm : 0.0f;
                    const float low = low_pass(input, low_, state.low);
                    const float upper = low_pass(input, upper_, state.upper);
                    // Complementary bands sum to the original sample without lookahead.
                    *pcm = current_[0] * low + current_[1] * (upper - low)
                         + current_[2] * (input - upper);
                }
            }
        }

        static constexpr uint32_t max_channels = 32;

    private:
        const float low_, upper_;
        const uint32_t ramp_;
        std::array<float, 2 * limit + 1> gain_{};
        std::atomic<uint32_t> requested_{flat};
        std::array<Channel, max_channels> filters_{};
        uint32_t active_{flat}, remaining_{};
        bool first_{true};
        Gains current_{}, target_{}, delta_{};
    };
}
