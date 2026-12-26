#pragma once

#include "wasapi_mix_deadline.hpp"
#include "windows_qpc.hpp"

namespace yokko::audio
{
    // Owned by the WASAPI thread. Wait only between callbacks, without holding
    // a render buffer. The device and shutdown signals always outrank the timer.
    class WasapiMixTimer
    {
    public:
        enum class Result { ready, paced, stop, missed };

        WasapiMixTimer(uint32_t period_us, WasapiMixDeadline::Mode mode) noexcept : deadline_(period_us, mode)
        {
            if (deadline_.enabled())
                timer_ = CreateWaitableTimerExW(nullptr, nullptr, CREATE_WAITABLE_TIMER_HIGH_RESOLUTION,
                    TIMER_MODIFY_STATE | SYNCHRONIZE);
            if (!timer_) deadline_.disable();
        }

        ~WasapiMixTimer() { if (timer_) CloseHandle(timer_); }
        WasapiMixTimer(const WasapiMixTimer&) = delete;
        WasapiMixTimer& operator=(const WasapiMixTimer&) = delete;

        Result wait(HANDLE stop, HANDLE audio, uint64_t mixer_boundary, uint64_t sample_triggers) noexcept
        {
            if (!deadline_.enabled()) return Result::ready;
            const auto previous = event_;
            event_ = qpc_time_100ns();
            const auto interval = previous ? elapsed(previous, event_) : 0;
            const auto delay = deadline_.on_event(interval, elapsed(event_, mixer_boundary), sample_triggers);
            if (delay == 0) return Result::ready;

            const auto spent = elapsed(event_, qpc_time_100ns());
            if (spent >= delay) return Result::ready;
            LARGE_INTEGER due{};
            due.QuadPart = -10LL * (delay - spent);
            if (!SetWaitableTimer(timer_, &due, 0, nullptr, nullptr, FALSE))
            {
                deadline_.disable();
                return Result::ready;
            }
            HANDLE events[]{stop, audio, timer_};
            auto result = WaitForMultipleObjects(3, events, FALSE, 20);
            if (result == WAIT_OBJECT_0 + 2)
            {
                const auto now = qpc_time_100ns();
                const auto tail = deadline_.early_wake_us(elapsed(event_, now));
                if (!tail) return Result::paced;
                // Between callbacks, with no device buffer held. Bound both
                // elapsed time and iterations in case of a broken counter.
                const auto until = now + 10ull * tail;
                for (unsigned i = 0; i < 8192 && qpc_time_100ns() < until; ++i)
                    YieldProcessor();
                result = WaitForMultipleObjects(2, events, FALSE, 0);
                if (result == WAIT_TIMEOUT) return Result::paced;
            }
            // If the next device notification arrived first, service it now
            // and keep immediate refills for the rest of this stream.
            deadline_.disable();
            return result == WAIT_OBJECT_0 ? Result::stop : Result::missed;
        }

        void completed(uint32_t work_us, bool restored) noexcept
        {
            if (restored) deadline_.disable();
            if (deadline_.enabled()) deadline_.completed(elapsed(event_, qpc_time_100ns()), work_us);
        }

    private:
        static uint32_t elapsed(uint64_t start, uint64_t end) noexcept
        {
            if (!start || end <= start) return 0;
            return static_cast<uint32_t>(std::min<uint64_t>((end - start) / 10, 1'000'000));
        }

        WasapiMixDeadline deadline_;
        HANDLE timer_ = nullptr;
        uint64_t event_ = 0;
    };
}
