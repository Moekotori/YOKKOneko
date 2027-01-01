#pragma once

#include "wasapi_cadence.hpp"
#include "wasapi_output.hpp"

#include <Windows.h>
#include <audioclient.h>
#include <chrono>

namespace yokko::audio
{
    // This runs before the first song buffer, on the thread that owns the
    // client. The check has no access to the mixer, PCM ring or song counters.
    struct WasapiExclusiveCheck
    {
        IAudioClient& client;
        IAudioRenderClient& renderer;
        IAudioClock& clock;
        HANDLE notification;
        uint32_t frames;
        uint32_t rate;
        uint32_t latency_frames;
        uint64_t frequency;

        HRESULT run(const WasapiCheck& check, uint32_t& stage) const noexcept
        {
            stage = 16;
            if (!WasapiCadence::within_budget(frames, rate, check.max_period_us)
                || !WasapiCadence::within_budget(latency_frames, rate, check.max_period_us))
                return AUDCLNT_E_BUFFER_SIZE_ERROR;
            if (WaitForSingleObject(check.cancel_event, 0) != WAIT_TIMEOUT) return E_ABORT;
            if (frames == check.verified_frames) return S_OK;

            stage = 17;
            HRESULT result = silence();
            if (FAILED(result)) return result;
            result = client.Start();
            if (FAILED(result)) return result;
            result = measure(check.cancel_event, stage);
            const HRESULT stopped = client.Stop();
            if (FAILED(result)) return result;

            // Reuse the same exclusive client and event. Reset both queued
            // silence and the IAudioClock origin before rendering song frame 0.
            stage = 20;
            if (FAILED(stopped)) return stopped;
            result = client.Reset();
            if (FAILED(result)) return result;
            if (!ResetEvent(notification)) return HRESULT_FROM_WIN32(GetLastError());
            return WaitForSingleObject(check.cancel_event, 0) == WAIT_TIMEOUT ? S_OK : E_ABORT;
        }

    private:
        HRESULT silence() const noexcept
        {
            BYTE* buffer = nullptr;
            const HRESULT result = renderer.GetBuffer(frames, &buffer);
            if (FAILED(result)) return result;
            return renderer.ReleaseBuffer(frames, AUDCLNT_BUFFERFLAGS_SILENT);
        }

        HRESULT measure(HANDLE cancel, uint32_t& stage) const noexcept
        {
            using Clock = std::chrono::steady_clock;
            using namespace std::chrono;
            const auto start = Clock::now();
            const auto period = static_cast<uint32_t>((uint64_t{frames} * 1'000'000 + rate / 2) / rate);
            WasapiCadence cadence(period);
            HANDLE events[]{cancel, notification};
            for (unsigned i = 0; i <= WasapiCadence::intervals; ++i)
            {
                const DWORD wake = WaitForMultipleObjects(2, events, FALSE, i == 0 ? 55 : 20);
                if (wake == WAIT_OBJECT_0) return E_ABORT;
                if (wake == WAIT_FAILED) return HRESULT_FROM_WIN32(GetLastError());
                const auto elapsed = duration_cast<microseconds>(Clock::now() - start).count();
                if (wake != WAIT_OBJECT_0 + 1 || elapsed > 160'000)
                {
                    stage = 18;
                    return HRESULT_FROM_WIN32(ERROR_TIMEOUT);
                }
                const HRESULT result = silence();
                if (FAILED(result)) return result;
                UINT64 position = 0, qpc = 0;
                const HRESULT sample = clock.GetPosition(&position, &qpc);
                cadence.observe(static_cast<uint64_t>(elapsed), position, SUCCEEDED(sample) ? qpc : 0);
            }
            stage = 18;
            if (!cadence.stable()) return HRESULT_FROM_WIN32(ERROR_NOT_READY);
            stage = 19;
            return cadence.clock_advances(frequency) ? S_OK : E_FAIL;
        }
    };
}
