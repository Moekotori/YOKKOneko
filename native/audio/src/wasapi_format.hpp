#pragma once

#include "yokko_audio.h"
#include <Windows.h>
#include <audioclient.h>
#include <ksmedia.h>

namespace yokko::audio
{
    inline WAVEFORMATEXTENSIBLE wasapi_format(
        uint32_t rate, uint32_t channels, yokko_audio_sample_format type) noexcept
    {
        WAVEFORMATEXTENSIBLE result{};
        auto& format = result.Format;
        format.wFormatTag = WAVE_FORMAT_EXTENSIBLE;
        format.cbSize = sizeof(result) - sizeof(format);
        format.nChannels = static_cast<WORD>(channels);
        format.nSamplesPerSec = rate;
        format.wBitsPerSample = type == YOKKO_AUDIO_SAMPLE_PCM16 ? 16
            : type == YOKKO_AUDIO_SAMPLE_PCM24_PACKED ? 24 : 32;
        format.nBlockAlign = static_cast<WORD>(channels * format.wBitsPerSample / 8);
        format.nAvgBytesPerSec = rate * format.nBlockAlign;
        result.Samples.wValidBitsPerSample =
            type == YOKKO_AUDIO_SAMPLE_PCM24_IN_32 ? 24 : format.wBitsPerSample;
        result.dwChannelMask = channels == 1 ? SPEAKER_FRONT_CENTER : SPEAKER_FRONT_LEFT | SPEAKER_FRONT_RIGHT;
        result.SubFormat = type == YOKKO_AUDIO_SAMPLE_FLOAT32 ? KSDATAFORMAT_SUBTYPE_IEEE_FLOAT : KSDATAFORMAT_SUBTYPE_PCM;
        return result;
    }

    template <typename Query>
    HRESULT select_exclusive_format(uint32_t rate, uint32_t channels,
        WAVEFORMATEXTENSIBLE& selected, yokko_audio_sample_format& type, Query query) noexcept
    {
        constexpr yokko_audio_sample_format candidates[]{
            YOKKO_AUDIO_SAMPLE_FLOAT32, YOKKO_AUDIO_SAMPLE_PCM32,
            YOKKO_AUDIO_SAMPLE_PCM24_IN_32, YOKKO_AUDIO_SAMPLE_PCM24_PACKED, YOKKO_AUDIO_SAMPLE_PCM16
        };
        for (const auto candidate : candidates)
        {
            auto wave = wasapi_format(rate, channels, candidate);
            HRESULT result = query(wave.Format);
            // Some drivers accept stereo PCM only with the stand-alone
            // descriptor. Never mislabel a 24-in-32 container as 32-bit PCM.
            if ((result == AUDCLNT_E_UNSUPPORTED_FORMAT || result == E_INVALIDARG) && channels <= 2
                && wave.Samples.wValidBitsPerSample == wave.Format.wBitsPerSample)
            {
                wave.Format.wFormatTag = candidate == YOKKO_AUDIO_SAMPLE_FLOAT32
                    ? WAVE_FORMAT_IEEE_FLOAT : WAVE_FORMAT_PCM;
                wave.Format.cbSize = 0;
                result = query(wave.Format);
            }
            if (result == S_OK)
            {
                selected = wave;
                type = candidate;
                return S_OK;
            }
            if (FAILED(result) && result != AUDCLNT_E_UNSUPPORTED_FORMAT && result != E_INVALIDARG)
                return result;
        }
        return AUDCLNT_E_UNSUPPORTED_FORMAT;
    }
}
