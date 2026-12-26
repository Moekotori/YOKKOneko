#pragma once

#include "yokko_audio.h"

#include <algorithm>
#include <cmath>
#include <cstddef>
#include <cstdint>

namespace yokko::audio
{
    // The mixer has already sanitized non-finite samples. Clamp the summed
    // sample before quantizing so overdriven chords cannot wrap sign.
    template <int32_t peak>
    inline int32_t wasapi_quantize(float sample) noexcept
    {
        const auto scaled = std::round(static_cast<double>(sample) * peak);
        return static_cast<int32_t>(std::clamp(scaled, -1.0 - peak, static_cast<double>(peak)));
    }

    inline void convert_wasapi_pcm(const float* input, uint8_t* output, size_t count,
        yokko_audio_sample_format format) noexcept
    {
        if (format == YOKKO_AUDIO_SAMPLE_PCM24_PACKED)
        {
            for (size_t i = 0; i < count; ++i)
            {
                const auto value = static_cast<uint32_t>(wasapi_quantize<8'388'607>(input[i]));
                output[3 * i] = static_cast<uint8_t>(value);
                output[3 * i + 1] = static_cast<uint8_t>(value >> 8);
                output[3 * i + 2] = static_cast<uint8_t>(value >> 16);
            }
        }
        else if (format == YOKKO_AUDIO_SAMPLE_PCM16)
        {
            auto* samples = reinterpret_cast<int16_t*>(output);
            for (size_t i = 0; i < count; ++i)
                samples[i] = static_cast<int16_t>(wasapi_quantize<32767>(input[i]));
        }
        else
        {
            auto* samples = reinterpret_cast<int32_t*>(output);
            for (size_t i = 0; i < count; ++i)
                samples[i] = format == YOKKO_AUDIO_SAMPLE_PCM24_IN_32
                    ? wasapi_quantize<8'388'607>(input[i]) * 256
                    : wasapi_quantize<2'147'483'647>(input[i]);
        }
    }
}
