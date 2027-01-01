#include "wasapi_output.hpp"
#include "wasapi_queue.hpp"

#include "audio_engine.hpp"

#define NOMINMAX
#include "wasapi_devices.hpp"
#include "wasapi_mix_timer.hpp"
#include "wasapi_clock_watch.hpp"
#include "wasapi_exclusive_check.hpp"
#include "wasapi_format.hpp"
#include "wasapi_pcm.hpp"
#include <Windows.h>
#include <audioclient.h>
#include <avrt.h>

#include <algorithm>
#include <atomic>
#include <cmath>
#include <condition_variable>
#include <cstdint>
#include <limits>
#include <mutex>
#include <string>
#include <thread>
#include <vector>

using Microsoft::WRL::ComPtr;

namespace
{
    constexpr REFERENCE_TIME reference_times_per_second = 10'000'000;
    constexpr DWORD shared_low_period_stream_flags =
        AUDCLNT_STREAMFLAGS_EVENTCALLBACK;
    constexpr DWORD shared_legacy_stream_flags =
        AUDCLNT_STREAMFLAGS_EVENTCALLBACK
        | AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM
        | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY;

    static_assert(
        (shared_low_period_stream_flags
         & (AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM
            | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY))
        == 0);

    struct OutputInitializationDetails
    {
        UINT32 period_frames = 0;
        bool current_period_known = false;
        uint32_t shared_explicit_period = 0;
        HRESULT shared_explicit_period_error = S_OK;
    };

    uint32_t reference_time_to_frames(
        const REFERENCE_TIME time,
        const uint32_t sample_rate) noexcept
    {
        if (time <= 0)
            return 0;

        const auto frames = static_cast<uint64_t>(
            (static_cast<long double>(time) * sample_rate
             + reference_times_per_second - 1)
            / reference_times_per_second);
        return static_cast<uint32_t>(std::min<uint64_t>(
            frames,
            std::numeric_limits<uint32_t>::max()));
    }

    REFERENCE_TIME frames_to_reference_time(
        const uint32_t frames,
        const uint32_t sample_rate) noexcept
    {
        return static_cast<REFERENCE_TIME>(
            (static_cast<uint64_t>(frames) * reference_times_per_second
             + sample_rate - 1)
            / sample_rate);
    }

    HRESULT set_shared_client_properties(
        const ComPtr<IAudioClient>& audio_client) noexcept
    {
        ComPtr<IAudioClient2> audio_client2;
        const HRESULT query_result = audio_client.As(&audio_client2);
        if (FAILED(query_result))
            return query_result;

        AudioClientProperties properties{};
        properties.cbSize = sizeof(properties);
        properties.bIsOffload = FALSE;
        properties.eCategory = AudioCategory_GameMedia;
        properties.Options = AUDCLNT_STREAMOPTIONS_NONE;
        return audio_client2->SetClientProperties(&properties);
    }

    UINT32 get_shared_period_frames(
        const ComPtr<IAudioClient>& audio_client,
        const uint32_t sample_rate,
        const UINT32 fallback_frames,
        bool& current_period_known) noexcept
    {
        ComPtr<IAudioClient3> audio_client3;
        if (SUCCEEDED(audio_client.As(&audio_client3)))
        {
            WAVEFORMATEX* current_format = nullptr;
            UINT32 current_period = 0;
            const HRESULT current_result =
                audio_client3->GetCurrentSharedModeEnginePeriod(
                    &current_format,
                    &current_period);
            const auto stream_period = SUCCEEDED(current_result) && current_format != nullptr
                ? yokko::audio::shared_stream_period(
                      current_period, current_format->nSamplesPerSec, sample_rate)
                : 0;
            CoTaskMemFree(current_format);
            if (stream_period > 0)
            {
                current_period_known = true;
                return stream_period;
            }
        }

        REFERENCE_TIME default_period = 0;
        if (SUCCEEDED(audio_client->GetDevicePeriod(
                &default_period,
                nullptr)))
        {
            const UINT32 default_period_frames =
                reference_time_to_frames(default_period, sample_rate);
            if (default_period_frames > 0)
                return default_period_frames;
        }

        return fallback_frames;
    }

    uint32_t callback_duration_microseconds(
        const LARGE_INTEGER start,
        const LARGE_INTEGER finish,
        const LARGE_INTEGER frequency) noexcept
    {
        if (frequency.QuadPart <= 0 || finish.QuadPart <= start.QuadPart)
            return 0;

        const long double microseconds =
            static_cast<long double>(finish.QuadPart - start.QuadPart)
            * 1'000'000.0L
            / static_cast<long double>(frequency.QuadPart);
        return static_cast<uint32_t>(std::min<long double>(
            std::ceil(microseconds),
            std::numeric_limits<uint32_t>::max()));
    }

}

namespace yokko::audio
{
    class WasapiOutput::Impl
    {
    public:
        explicit Impl(AudioEngine& engine)
            : engine_(engine)
        {
        }

        ~Impl()
        {
            close();
        }

        yokko_audio_result open(
            const yokko_audio_output_config& config,
            yokko_audio_output_status& status,
            const WasapiCheck* check) noexcept
        {
            close();
            backend_ = config.backend;
            preferred_buffer_frames_ = config.preferred_buffer_frames;
            device_id_ = config.device_id == nullptr ? L"" : config.device_id;

            stop_event_ = CreateEventW(nullptr, TRUE, FALSE, nullptr);
            audio_event_ = CreateEventW(nullptr, FALSE, FALSE, nullptr);
            if (stop_event_ == nullptr || audio_event_ == nullptr)
            {
                close_handles();
                return YOKKO_AUDIO_INTERNAL_ERROR;
            }

            {
                std::lock_guard lock(initialization_mutex_);
                initialization_complete_ = false;
                initialization_result_ = YOKKO_AUDIO_INTERNAL_ERROR;
                initialized_status_ = {};
            }

            try
            {
                thread_ = std::thread([this, options = check ? *check : WasapiCheck{}] { run(options); });
            }
            catch (...)
            {
                close_handles();
                return YOKKO_AUDIO_INTERNAL_ERROR;
            }

            std::unique_lock lock(initialization_mutex_);
            initialization_changed_.wait(
                lock,
                [this] { return initialization_complete_; });
            const yokko_audio_result result = initialization_result_;
            status = initialized_status_;
            lock.unlock();

            if (result != YOKKO_AUDIO_OK)
                close();
            return result;
        }

        void close() noexcept
        {
            if (stop_event_ != nullptr)
                SetEvent(stop_event_);
            if (thread_.joinable())
                thread_.join();
            close_handles();
        }

    private:
        void run(const WasapiCheck& check) noexcept
        {
            WasapiApartment apartment;
            if (!apartment.ready())
            {
                finish_initialization(YOKKO_AUDIO_BACKEND_UNAVAILABLE, {});
                return;
            }

            ComPtr<IMMDevice> device;
            ComPtr<IAudioClient> audio_client;
            ComPtr<IAudioRenderClient> render_client;
            ComPtr<IAudioClock> audio_clock;
            uint32_t error_stage = 1;

            const auto cancelled = [&check] {
                return check.cancel_event && WaitForSingleObject(check.cancel_event, 0) != WAIT_TIMEOUT;
            };
            HRESULT result = cancelled() ? E_ABORT
                : activate_endpoint(device_id_.c_str(), device, audio_client, error_stage);

            WAVEFORMATEXTENSIBLE selected_format{};
            yokko_audio_sample_format selected_sample_format =
                YOKKO_AUDIO_SAMPLE_FLOAT32;
            if (SUCCEEDED(result))
            {
                error_stage = 4;
                result = select_format(
                    *audio_client.Get(),
                    selected_format,
                    selected_sample_format);
            }

            UINT32 buffer_frames = 0;
            OutputInitializationDetails initialization_details;
            REFERENCE_TIME stream_latency = 0;
            if (SUCCEEDED(result) && cancelled()) result = E_ABORT;
            if (SUCCEEDED(result))
            {
                error_stage = 5;
                result = initialize_client(
                    *device.Get(),
                    audio_client,
                    selected_format,
                    buffer_frames,
                    initialization_details);
            }
            if (SUCCEEDED(result))
            {
                error_stage = 6;
                result = audio_client->SetEventHandle(audio_event_);
            }
            if (SUCCEEDED(result))
            {
                error_stage = 7;
                result = audio_client->GetStreamLatency(&stream_latency);
            }
            if (SUCCEEDED(result))
            {
                error_stage = 8;
                result = audio_client->GetService(
                    __uuidof(IAudioRenderClient),
                    reinterpret_cast<void**>(render_client.GetAddressOf()));
            }
            if (SUCCEEDED(result))
            {
                error_stage = 9;
                result = audio_client->GetService(
                    __uuidof(IAudioClock),
                    reinterpret_cast<void**>(audio_clock.GetAddressOf()));
            }

            UINT64 clock_frequency = 0;
            if (SUCCEEDED(result))
            {
                error_stage = 10;
                result = audio_clock->GetFrequency(&clock_frequency);
                if (SUCCEEDED(result) && clock_frequency == 0) result = E_FAIL;
            }

            DWORD task_index = 0;
            HANDLE mmcss_task = nullptr;
            if (SUCCEEDED(result))
            {
                error_stage = 11;
                mmcss_task =
                    AvSetMmThreadCharacteristicsW(L"Pro Audio", &task_index);
                if (mmcss_task == nullptr)
                    result = HRESULT_FROM_WIN32(GetLastError());
            }

            auto queue_mode = WasapiQueue::Mode::full;
            if (backend_ == YOKKO_AUDIO_BACKEND_WASAPI_SHARED && preferred_buffer_frames_ == 0)
            {
                if (initialization_details.shared_explicit_period != 0)
                    queue_mode = WasapiQueue::Mode::explicit_period;
                else if (initialization_details.current_period_known)
                    queue_mode = WasapiQueue::Mode::converted;
            }
            WasapiQueue queue(buffer_frames, initialization_details.period_frames,
                engine_.sample_rate(), queue_mode);
            if (backend_ == YOKKO_AUDIO_BACKEND_WASAPI_SHARED)
                engine_.report_shared_queue(queue.target(), false);
            const uint32_t driver_latency = reference_time_to_frames(stream_latency, engine_.sample_rate());
            const uint32_t latency_frames = std::max(driver_latency, queue.target());
            const uint32_t callback_period_frames =
                initialization_details.period_frames > 0
                    ? initialization_details.period_frames
                    : buffer_frames;
            const uint32_t callback_budget_microseconds =
                static_cast<uint32_t>(
                    (static_cast<uint64_t>(callback_period_frames) * 1'000'000
                     + engine_.sample_rate() - 1)
                    / engine_.sample_rate());
            const bool exclusive = backend_ == YOKKO_AUDIO_BACKEND_WASAPI_EXCLUSIVE;
            const bool can_pace = exclusive ? preferred_buffer_frames_ == 0
                : initialization_details.current_period_known && !queue.full();
            const auto mix_mode = exclusive ? WasapiMixDeadline::Mode::exclusive
                : queue_mode == WasapiQueue::Mode::explicit_period ? WasapiMixDeadline::Mode::shared_native
                : WasapiMixDeadline::Mode::shared;
            WasapiMixTimer mix_timer(can_pace && engine_.has_keysounds() ? callback_budget_microseconds : 0, mix_mode);
            LARGE_INTEGER performance_frequency{};
            QueryPerformanceFrequency(&performance_frequency);
            std::vector<float> conversion_buffer;
            if (SUCCEEDED(result)
                && selected_sample_format != YOKKO_AUDIO_SAMPLE_FLOAT32)
            {
                try
                {
                    conversion_buffer.resize(
                        static_cast<size_t>(buffer_frames) * engine_.channels());
                }
                catch (...)
                {
                    result = E_OUTOFMEMORY;
                }
            }

            if (SUCCEEDED(result) && check.cancel_event)
            {
                const WasapiExclusiveCheck startup{*audio_client.Get(), *render_client.Get(),
                    *audio_clock.Get(), audio_event_, buffer_frames, engine_.sample_rate(), latency_frames, clock_frequency};
                result = startup.run(check, error_stage);
            }

            if (SUCCEEDED(result))
            {
                error_stage = 12;
                result = fill_available_buffer(
                    *audio_client.Get(),
                    *render_client.Get(),
                    queue,
                    selected_sample_format,
                    conversion_buffer);
            }
            if (SUCCEEDED(result))
            {
                error_stage = 13;
                result = audio_client->Start();
            }

            yokko_audio_output_status output_status{};
            output_status.struct_size = sizeof(output_status);
            output_status.backend = backend_;
            output_status.sample_format = selected_sample_format;
            output_status.sample_rate = engine_.sample_rate();
            output_status.channels = engine_.channels();
            output_status.buffer_frames = buffer_frames;
            output_status.latency_frames = latency_frames;
            output_status.is_active = SUCCEEDED(result) ? 1u : 0u;
            output_status.backend_error = result;
            output_status.backend_error_stage =
                SUCCEEDED(result) ? 0u : error_stage;
            output_status.period_frames =
                initialization_details.period_frames;
            output_status.shared_explicit_period =
                initialization_details.shared_explicit_period;
            output_status.shared_explicit_period_error =
                initialization_details.shared_explicit_period_error;

            finish_initialization(
                SUCCEEDED(result)
                    ? YOKKO_AUDIO_OK
                    : YOKKO_AUDIO_BACKEND_UNAVAILABLE,
                output_status);

            if (SUCCEEDED(result))
            {
                HANDLE events[]{stop_event_, audio_event_};
                // Device removal can stop notifications completely. An exclusive
                // round should freeze promptly and release the invalid endpoint.
                const DWORD timeout_ms = backend_ == YOKKO_AUDIO_BACKEND_WASAPI_EXCLUSIVE
                    ? static_cast<DWORD>(std::clamp<uint64_t>(uint64_t{callback_budget_microseconds} * 8 / 1000, 250, 2000))
                    : 2000;
                LARGE_INTEGER previous_callback_start{};
                WasapiClockWatch clock_watch(callback_budget_microseconds);
                uint64_t mixer_boundary = 0;
                bool missed_packet = false;
                while (true)
                {
                    const DWORD wait_result =
                        WaitForMultipleObjects(2, events, FALSE, timeout_ms);
                    if (wait_result == WAIT_OBJECT_0)
                        break;
                    if (wait_result == WAIT_TIMEOUT)
                    {
                        engine_.report_output_failure(HRESULT_FROM_WIN32(ERROR_TIMEOUT), 14);
                        break;
                    }
                    if (wait_result != WAIT_OBJECT_0 + 1)
                    {
                        engine_.report_output_failure(
                            HRESULT_FROM_WIN32(GetLastError()),
                            14);
                        break;
                    }

                    const auto wake = mix_timer.wait(stop_event_, audio_event_, mixer_boundary,
                        engine_.sample_triggers_consumed());
                    mixer_boundary = 0;
                    if (wake == WasapiMixTimer::Result::stop) break;
                    if (wake == WasapiMixTimer::Result::missed) engine_.report_callback_overload();

                    LARGE_INTEGER callback_start{};
                    LARGE_INTEGER callback_finish{};
                    QueryPerformanceCounter(&callback_start);
                    const uint32_t callback_interval_microseconds =
                        previous_callback_start.QuadPart == 0
                            ? 0
                            : callback_duration_microseconds(
                                previous_callback_start,
                                callback_start,
                                performance_frequency);
                    previous_callback_start = callback_start;
                    const HRESULT fill_result = fill_available_buffer(
                        *audio_client.Get(),
                        *render_client.Get(),
                        queue,
                        selected_sample_format,
                        conversion_buffer,
                        wake == WasapiMixTimer::Result::paced, exclusive && !missed_packet);
                    missed_packet = fill_result == S_FALSE;
                    if (missed_packet) engine_.report_callback_overload();

                    UINT64 device_position = 0;
                    UINT64 observation_time_100ns = 0;
                    HRESULT clock_result = audio_clock->GetPosition(
                        &device_position,
                        &observation_time_100ns);
                    if (clock_result == S_FALSE)
                    {
                        clock_result = audio_clock->GetPosition(
                            &device_position,
                            &observation_time_100ns);
                    }
                    if (clock_watch.observe(device_position, SUCCEEDED(clock_result) ? observation_time_100ns : 0,
                                            callback_interval_microseconds))
                    {
                        const uint64_t presented_frames =
                            static_cast<uint64_t>(
                                static_cast<long double>(device_position)
                                * engine_.sample_rate()
                                / clock_frequency);
                        engine_.report_presented_position(
                            presented_frames,
                            std::max(driver_latency, queue.target()),
                            observation_time_100ns);
                        if (can_pace && !exclusive && clock_result == S_OK)
                            mixer_boundary = queue.mixer_boundary_100ns(
                                engine_.device_frames_rendered(), presented_frames, observation_time_100ns);
                    }

                    QueryPerformanceCounter(&callback_finish);
                    const uint32_t work_us = callback_duration_microseconds(
                        callback_start, callback_finish, performance_frequency);
                    mix_timer.completed(work_us, missed_packet || (!exclusive && queue.restored()));
                    engine_.report_callback_timing(
                        work_us,
                        callback_budget_microseconds,
                        callback_interval_microseconds);

                    if (FAILED(fill_result))
                    {
                        engine_.report_output_failure(fill_result, 15);
                        break;
                    }
                    if (clock_watch.expired() || clock_result == AUDCLNT_E_DEVICE_INVALIDATED ||
                        clock_result == AUDCLNT_E_RESOURCES_INVALIDATED ||
                        clock_result == AUDCLNT_E_SERVICE_NOT_RUNNING)
                    {
                        engine_.report_output_failure(FAILED(clock_result) ? clock_result : HRESULT_FROM_WIN32(ERROR_TIMEOUT), 21);
                        break;
                    }
                }
            }

            if (audio_client != nullptr)
                audio_client->Stop();
            if (mmcss_task != nullptr)
                AvRevertMmThreadCharacteristics(mmcss_task);
        }

        HRESULT select_format(
            IAudioClient& client,
            WAVEFORMATEXTENSIBLE& format,
            yokko_audio_sample_format& type) const noexcept
        {
            if (backend_ == YOKKO_AUDIO_BACKEND_WASAPI_SHARED)
            {
                // Shared fallback initialization allows the system converter.
                type = YOKKO_AUDIO_SAMPLE_FLOAT32;
                format = wasapi_format(engine_.sample_rate(), engine_.channels(), type);
                return S_OK;
            }
            return select_exclusive_format(engine_.sample_rate(), engine_.channels(), format, type,
                [&client](const WAVEFORMATEX& candidate) {
                    return client.IsFormatSupported(AUDCLNT_SHAREMODE_EXCLUSIVE, &candidate, nullptr);
                });
        }

        HRESULT initialize_client(
            IMMDevice& device,
            ComPtr<IAudioClient>& audio_client,
            const WAVEFORMATEXTENSIBLE& format,
            UINT32& buffer_frames,
            OutputInitializationDetails& details) const noexcept
        {
            details = {};
            const AUDCLNT_SHAREMODE share_mode =
                backend_ == YOKKO_AUDIO_BACKEND_WASAPI_EXCLUSIVE
                    ? AUDCLNT_SHAREMODE_EXCLUSIVE
                    : AUDCLNT_SHAREMODE_SHARED;
            DWORD stream_flags = AUDCLNT_STREAMFLAGS_EVENTCALLBACK;
            REFERENCE_TIME buffer_duration = 0;
            REFERENCE_TIME periodicity = 0;

            if (share_mode == AUDCLNT_SHAREMODE_EXCLUSIVE)
            {
                REFERENCE_TIME minimum_period = 0;
                const HRESULT period_result =
                    audio_client->GetDevicePeriod(nullptr, &minimum_period);
                if (FAILED(period_result))
                    return period_result;

                buffer_duration = std::max(
                    frames_to_reference_time(
                        preferred_buffer_frames_,
                        engine_.sample_rate()),
                    minimum_period);
                periodicity = buffer_duration;
            }
            else
            {
                stream_flags = shared_legacy_stream_flags;

                ComPtr<IAudioClient3> audio_client3;
                const HRESULT properties_result =
                    set_shared_client_properties(audio_client);
                const HRESULT client3_result =
                    audio_client.As(&audio_client3);
                if (FAILED(properties_result))
                {
                    details.shared_explicit_period_error =
                        properties_result;
                }
                else if (FAILED(client3_result))
                {
                    details.shared_explicit_period_error = client3_result;
                }
                else
                {
                    UINT32 default_period = 0;
                    UINT32 fundamental_period = 0;
                    UINT32 minimum_period = 0;
                    UINT32 maximum_period = 0;
                    HRESULT period_result =
                        audio_client3->GetSharedModeEnginePeriod(
                            &format.Format,
                            &default_period,
                            &fundamental_period,
                            &minimum_period,
                            &maximum_period);

                    if (SUCCEEDED(period_result)
                        && fundamental_period > 0
                        && minimum_period > 0
                        && maximum_period >= minimum_period)
                    {
                        UINT32 desired_period = std::clamp(
                            preferred_buffer_frames_,
                            minimum_period,
                            maximum_period);
                        desired_period = static_cast<UINT32>(
                            (static_cast<uint64_t>(desired_period)
                             + fundamental_period / 2)
                            / fundamental_period
                            * fundamental_period);
                        desired_period = std::clamp(
                            desired_period,
                            minimum_period,
                            maximum_period);

                        const HRESULT low_latency_result =
                            audio_client3->InitializeSharedAudioStream(
                                shared_low_period_stream_flags,
                                desired_period,
                                &format.Format,
                                nullptr);
                        if (SUCCEEDED(low_latency_result))
                        {
                            const HRESULT buffer_result =
                                audio_client->GetBufferSize(&buffer_frames);
                            if (SUCCEEDED(buffer_result))
                            {
                                details.period_frames =
                                    get_shared_period_frames(
                                        audio_client,
                                        engine_.sample_rate(),
                                        desired_period,
                                        details.current_period_known);
                                details.shared_explicit_period = 1;
                            }
                            return buffer_result;
                        }

                        details.shared_explicit_period_error =
                            low_latency_result;

                        // A shared engine can already be locked to another
                        // period. Re-activate the client before using the
                        // compatible legacy shared-mode initialization below.
                        audio_client.Reset();
                        const HRESULT reactivate_result = device.Activate(
                            __uuidof(IAudioClient),
                            CLSCTX_ALL,
                            nullptr,
                            reinterpret_cast<void**>(
                                audio_client.GetAddressOf()));
                        if (FAILED(reactivate_result))
                            return reactivate_result;

                        set_shared_client_properties(audio_client);
                    }
                    else
                    {
                        details.shared_explicit_period_error =
                            FAILED(period_result)
                                ? period_result
                                : E_UNEXPECTED;
                    }
                }
            }

            HRESULT result = audio_client->Initialize(
                share_mode,
                stream_flags,
                buffer_duration,
                periodicity,
                &format.Format,
                nullptr);

            if (result == AUDCLNT_E_BUFFER_SIZE_NOT_ALIGNED)
            {
                UINT32 aligned_frames = 0;
                result = audio_client->GetBufferSize(&aligned_frames);
                if (FAILED(result))
                    return result;

                audio_client.Reset();
                result = device.Activate(
                    __uuidof(IAudioClient),
                    CLSCTX_ALL,
                    nullptr,
                    reinterpret_cast<void**>(audio_client.GetAddressOf()));
                if (FAILED(result))
                    return result;

                if (share_mode == AUDCLNT_SHAREMODE_SHARED)
                    set_shared_client_properties(audio_client);

                buffer_duration = frames_to_reference_time(
                    aligned_frames,
                    engine_.sample_rate());
                periodicity =
                    share_mode == AUDCLNT_SHAREMODE_EXCLUSIVE
                        ? buffer_duration
                        : 0;
                result = audio_client->Initialize(
                    share_mode,
                    stream_flags,
                    buffer_duration,
                    periodicity,
                    &format.Format,
                    nullptr);
            }

            if (FAILED(result))
                return result;
            result = audio_client->GetBufferSize(&buffer_frames);
            if (FAILED(result))
                return result;

            details.period_frames =
                share_mode == AUDCLNT_SHAREMODE_SHARED
                    ? get_shared_period_frames(
                          audio_client,
                          engine_.sample_rate(),
                          buffer_frames,
                          details.current_period_known)
                    : buffer_frames;
            return S_OK;
        }

        HRESULT fill_available_buffer(
            IAudioClient& audio_client,
            IAudioRenderClient& render_client,
            WasapiQueue& queue,
            const yokko_audio_sample_format sample_format,
            std::vector<float>& conversion_buffer,
            bool paced = false, bool allow_missing_packet = false) noexcept
        {
            UINT32 available_frames = queue.target();
            if (backend_ == YOKKO_AUDIO_BACKEND_WASAPI_SHARED)
            {
                UINT32 padding = 0;
                const HRESULT padding_result =
                    audio_client.GetCurrentPadding(&padding);
                if (FAILED(padding_result))
                    return padding_result;
                const auto previous_target = queue.target();
                available_frames = queue.frames_to_write(padding, paced);
                if (previous_target != queue.target())
                    engine_.report_shared_queue(queue.target(), queue.full());
                if (available_frames == 0)
                    return S_OK;
            }

            BYTE* device_buffer = nullptr;
            HRESULT result =
                render_client.GetBuffer(available_frames, &device_buffer);
            // The exclusive packet can be unavailable for a single device
            // pass. No PCM was consumed. Retry only on the next notification.
            if (allow_missing_packet && result == AUDCLNT_E_BUFFER_ERROR) return S_FALSE;
            if (FAILED(result))
                return result;

            uint32_t rendered_frames = 0;
            if (sample_format == YOKKO_AUDIO_SAMPLE_FLOAT32)
            {
                engine_.render(
                    reinterpret_cast<float*>(device_buffer),
                    available_frames,
                    rendered_frames);
            }
            else
            {
                engine_.render(
                    conversion_buffer.data(),
                    available_frames,
                    rendered_frames);
                convert_wasapi_pcm(
                    conversion_buffer.data(),
                    device_buffer,
                    static_cast<size_t>(available_frames) * engine_.channels(),
                    sample_format);
            }

            return render_client.ReleaseBuffer(available_frames, 0);
        }

        void finish_initialization(
            const yokko_audio_result result,
            const yokko_audio_output_status& status) noexcept
        {
            {
                std::lock_guard lock(initialization_mutex_);
                initialization_result_ = result;
                initialized_status_ = status;
                initialization_complete_ = true;
            }
            initialization_changed_.notify_all();
        }

        void close_handles() noexcept
        {
            if (audio_event_ != nullptr)
            {
                CloseHandle(audio_event_);
                audio_event_ = nullptr;
            }
            if (stop_event_ != nullptr)
            {
                CloseHandle(stop_event_);
                stop_event_ = nullptr;
            }
        }

        AudioEngine& engine_;
        yokko_audio_backend_mode backend_ = YOKKO_AUDIO_BACKEND_WASAPI_SHARED;
        uint32_t preferred_buffer_frames_ = 0;
        std::wstring device_id_;
        HANDLE stop_event_ = nullptr;
        HANDLE audio_event_ = nullptr;
        std::thread thread_;
        std::mutex initialization_mutex_;
        std::condition_variable initialization_changed_;
        bool initialization_complete_ = false;
        yokko_audio_result initialization_result_ = YOKKO_AUDIO_INTERNAL_ERROR;
        yokko_audio_output_status initialized_status_{};
    };

    WasapiOutput::WasapiOutput(AudioEngine& engine)
        : implementation_(std::make_unique<Impl>(engine))
    {
    }

    WasapiOutput::~WasapiOutput() = default;

    yokko_audio_result WasapiOutput::open(
        const yokko_audio_output_config& config,
        yokko_audio_output_status& status,
        const WasapiCheck* check) noexcept
    {
        return implementation_->open(config, status, check);
    }

    void WasapiOutput::close() noexcept
    {
        implementation_->close();
    }
}
