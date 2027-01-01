#pragma once

#include <algorithm>
#include <atomic>
#include <cstdint>
#include <memory>
#include <new>

namespace yokko::audio
{
    // One-shot post-mix effect, after the last judgement. The control thread
    // publishes prepared storage once and only resets it after callback drain.
    class OutputBrake
    {
    public:
        bool begin(uint32_t frames, uint32_t channels) noexcept
        {
            if (samples_ || frames < 2) return false;
            // Integrated linear speed 1 -> 0 reads only the first half.
            samples_.reset(new (std::nothrow) float[(frames / 2 + 2) * channels]());
            if (!samples_) return false;
            position_ = 0;
            duration_.store(frames, std::memory_order_release);
            return true;
        }

        void reset() noexcept
        {
            duration_.store(0, std::memory_order_release);
            samples_.reset();
        }

        void apply(float* output, uint32_t count, uint32_t channels) noexcept
        {
            const auto length = duration_.load(std::memory_order_acquire);
            if (!length) return;
            const auto active = std::min(count, length - position_);
            for (uint32_t i = 0; i < active; ++i, ++position_, output += channels)
            {
                if (position_ < length / 2 + 2)
                    std::copy_n(output, channels, samples_.get() + position_ * channels);
                const double t = static_cast<double>(position_) / length;
                const double source = position_ * (1.0 - 0.5 * t);
                const auto left = static_cast<uint32_t>(source);
                const float fraction = static_cast<float>(source - left);
                const float gain = static_cast<float>((1 - t) * (1 - t) * (1 + t));
                const float* a = samples_.get() + left * channels;
                const float* b = position_ == 0 ? a : a + channels;
                for (uint32_t ch = 0; ch < channels; ++ch)
                    output[ch] = (a[ch] + fraction * (b[ch] - a[ch])) * gain;
            }
            std::fill_n(output, static_cast<size_t>(count - active) * channels, 0.0f);
        }

    private:
        std::unique_ptr<float[]> samples_;
        std::atomic<uint32_t> duration_{0};
        uint32_t position_{0};
    };
}
