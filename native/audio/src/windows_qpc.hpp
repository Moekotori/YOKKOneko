#pragma once

#include <Windows.h>
#include <cstdint>

namespace yokko::audio
{
    // IAudioClock::GetPosition timestamps use QPC in 100 ns units.
    inline uint64_t qpc_time_100ns() noexcept
    {
        LARGE_INTEGER counter{};
        LARGE_INTEGER frequency{};
        if (!QueryPerformanceCounter(&counter)
            || !QueryPerformanceFrequency(&frequency)
            || frequency.QuadPart <= 0)
            return 0;

        return static_cast<uint64_t>(
            static_cast<long double>(counter.QuadPart) * 10'000'000.0L
            / static_cast<long double>(frequency.QuadPart));
    }
}
