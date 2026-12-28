#include "audio_engine.hpp"
#include "wasapi_output.hpp"

#include <new>

struct yokko_audio_engine
{
    explicit yokko_audio_engine(const yokko_audio_config& config)
        : implementation(config)
    {
    }

    yokko::audio::AudioEngine implementation;
};

namespace
{
    constexpr uint32_t max_sample_rate = 768000;
    constexpr uint32_t max_channels = yokko::audio::OutputEqualizer::max_channels;
    constexpr uint32_t max_ring_capacity_frames = 1u << 24;

    bool valid_config(const yokko_audio_config& config) noexcept
    {
        return config.struct_size >= sizeof(yokko_audio_config)
               && config.sample_rate > 0
               && config.sample_rate <= max_sample_rate
               && config.channels > 0
               && config.channels <= max_channels
               && config.ring_capacity_frames > 0
               && config.ring_capacity_frames <= max_ring_capacity_frames
               && config.startup_threshold_frames <= config.ring_capacity_frames;
    }
}

extern "C"
{
    uint32_t YOKKO_AUDIO_CALL yokko_audio_get_abi_version(void)
    {
        return YOKKO_AUDIO_ABI_VERSION;
    }

    uint32_t YOKKO_AUDIO_CALL
        yokko_audio_get_sample_telemetry_abi_version(void)
    {
        return YOKKO_AUDIO_SAMPLE_TELEMETRY_ABI_VERSION;
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_create(
        const yokko_audio_config* config,
        yokko_audio_engine** engine)
    {
        if (config == nullptr || engine == nullptr || !valid_config(*config))
            return YOKKO_AUDIO_INVALID_ARGUMENT;

        *engine = nullptr;
        try
        {
            *engine = new yokko_audio_engine(*config);
            return YOKKO_AUDIO_OK;
        }
        catch (const std::bad_alloc&)
        {
            return YOKKO_AUDIO_OUT_OF_MEMORY;
        }
        catch (...)
        {
            return YOKKO_AUDIO_INTERNAL_ERROR;
        }
    }

    void YOKKO_AUDIO_CALL yokko_audio_destroy(yokko_audio_engine* engine)
    {
        delete engine;
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_start(
        yokko_audio_engine* engine)
    {
        return engine == nullptr
                   ? YOKKO_AUDIO_INVALID_ARGUMENT
                   : engine->implementation.start();
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_pause(
        yokko_audio_engine* engine)
    {
        return engine == nullptr
                   ? YOKKO_AUDIO_INVALID_ARGUMENT
                   : engine->implementation.pause();
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_stop(
        yokko_audio_engine* engine)
    {
        return engine == nullptr
                   ? YOKKO_AUDIO_INVALID_ARGUMENT
                   : engine->implementation.stop();
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_finish_pcm(yokko_audio_engine* engine)
    {
        return engine ? engine->implementation.finish_pcm() : YOKKO_AUDIO_INVALID_ARGUMENT;
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_submit_interleaved_f32(
        yokko_audio_engine* engine,
        const float* samples,
        const uint32_t frame_count,
        uint32_t* accepted_frames)
    {
        if (engine == nullptr || accepted_frames == nullptr)
            return YOKKO_AUDIO_INVALID_ARGUMENT;

        return engine->implementation.submit(
            samples,
            frame_count,
            *accepted_frames);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_register_sample_f32(
        yokko_audio_engine* engine,
        const float* samples,
        const uint32_t frame_count,
        uint32_t* sample_id)
    {
        if (engine == nullptr || sample_id == nullptr)
            return YOKKO_AUDIO_INVALID_ARGUMENT;

        return engine->implementation.register_sample(
            samples,
            frame_count,
            *sample_id);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_register_metronome_sample_f32(
        yokko_audio_engine* engine,
        const float* samples,
        const uint32_t frame_count,
        uint32_t* sample_id)
    {
        if (engine == nullptr || sample_id == nullptr)
            return YOKKO_AUDIO_INVALID_ARGUMENT;

        return engine->implementation.register_sample(
            samples,
            frame_count,
            *sample_id,
            true);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_set_mix_volumes(
        yokko_audio_engine* engine,
        const float music_volume,
        const float hit_sound_volume,
        const float metronome_volume)
    {
        return engine == nullptr
                   ? YOKKO_AUDIO_INVALID_ARGUMENT
                   : engine->implementation.set_mix_volumes(
                       music_volume,
                       hit_sound_volume,
                       metronome_volume);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_set_equalizer(
        yokko_audio_engine* engine, int32_t bass_db, int32_t mid_db, int32_t treble_db)
    {
        return engine == nullptr ? YOKKO_AUDIO_INVALID_ARGUMENT
                                 : engine->implementation.set_equalizer(bass_db, mid_db, treble_db);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_brake(
        yokko_audio_engine* engine, const uint32_t milliseconds)
    {
        return engine == nullptr ? YOKKO_AUDIO_INVALID_ARGUMENT
                                 : engine->implementation.brake(milliseconds);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_set_sample_playback_rate(
        yokko_audio_engine* engine,
        const float playback_rate)
    {
        return engine == nullptr
                   ? YOKKO_AUDIO_INVALID_ARGUMENT
                   : engine->implementation.set_sample_playback_rate(
                       playback_rate);
    }

    yokko_audio_result YOKKO_AUDIO_CALL
        yokko_audio_set_music_sample_playback_rate(
            yokko_audio_engine* engine,
            const float playback_rate)
    {
        return engine == nullptr
                   ? YOKKO_AUDIO_INVALID_ARGUMENT
                   : engine->implementation.set_music_sample_playback_rate(
                       playback_rate);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_trigger_sample(
        yokko_audio_engine* engine,
        const uint32_t sample_id)
    {
        return engine == nullptr
                   ? YOKKO_AUDIO_INVALID_ARGUMENT
                   : engine->implementation.trigger_sample(sample_id);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_trigger_sample_with_gain(
        yokko_audio_engine* engine,
        const uint32_t sample_id,
        const float gain)
    {
        return engine == nullptr
                   ? YOKKO_AUDIO_INVALID_ARGUMENT
                   : engine->implementation.trigger_sample(sample_id, gain);
    }

    yokko_audio_result YOKKO_AUDIO_CALL
        yokko_audio_trigger_music_sample_with_gain(
            yokko_audio_engine* engine,
            const uint32_t sample_id,
            const float gain)
    {
        return engine == nullptr
                   ? YOKKO_AUDIO_INVALID_ARGUMENT
                   : engine->implementation.trigger_music_sample(
                       sample_id,
                       gain);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_trigger_sample_traced(
        yokko_audio_engine* engine,
        const uint32_t sample_id,
        const float gain,
        const uint64_t capture_timestamp,
        const uint64_t timestamp_frequency,
        uint64_t* trace_id)
    {
        if (engine == nullptr || trace_id == nullptr)
            return YOKKO_AUDIO_INVALID_ARGUMENT;

        return engine->implementation.trigger_sample_traced(
            sample_id,
            gain,
            capture_timestamp,
            timestamp_frequency,
            *trace_id);
    }

    yokko_audio_result YOKKO_AUDIO_CALL
        yokko_audio_try_dequeue_sample_telemetry(
            yokko_audio_engine* engine,
            yokko_audio_sample_trigger_telemetry* telemetry)
    {
        if (engine == nullptr || telemetry == nullptr)
            return YOKKO_AUDIO_INVALID_ARGUMENT;

        return engine->implementation.try_dequeue_sample_telemetry(
            *telemetry);
    }

    yokko_audio_result YOKKO_AUDIO_CALL
        yokko_audio_get_sample_telemetry_status(
            const yokko_audio_engine* engine,
            yokko_audio_sample_telemetry_status* status)
    {
        if (engine == nullptr || status == nullptr
            || status->struct_size
                   < sizeof(yokko_audio_sample_telemetry_status))
            return YOKKO_AUDIO_INVALID_ARGUMENT;

        engine->implementation.get_sample_telemetry_status(*status);
        return YOKKO_AUDIO_OK;
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_start_looping_sample(
        yokko_audio_engine* engine,
        const uint32_t sample_id,
        const float gain,
        uint32_t* loop_id)
    {
        if (engine == nullptr || loop_id == nullptr)
            return YOKKO_AUDIO_INVALID_ARGUMENT;

        return engine->implementation.start_looping_sample(
            sample_id,
            gain,
            *loop_id);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_stop_looping_sample(
        yokko_audio_engine* engine,
        const uint32_t loop_id)
    {
        return engine == nullptr
                   ? YOKKO_AUDIO_INVALID_ARGUMENT
                   : engine->implementation.stop_looping_sample(loop_id);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_render_interleaved_f32(
        yokko_audio_engine* engine,
        float* output,
        const uint32_t frame_count,
        uint32_t* source_frames_rendered)
    {
        if (engine == nullptr || source_frames_rendered == nullptr)
            return YOKKO_AUDIO_INVALID_ARGUMENT;

        return engine->implementation.render(
            output,
            frame_count,
            *source_frames_rendered);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_report_presented_position(
        yokko_audio_engine* engine,
        const uint64_t presented_frame_position,
        const uint32_t output_latency_frames,
        const uint64_t observation_time_100ns)
    {
        return engine == nullptr
                   ? YOKKO_AUDIO_INVALID_ARGUMENT
                   : engine->implementation.report_presented_position(
                       presented_frame_position,
                       output_latency_frames,
                       observation_time_100ns);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_report_callback_timing(
        yokko_audio_engine* engine,
        const uint32_t duration_microseconds,
        const uint32_t budget_microseconds,
        const uint32_t interval_microseconds)
    {
        if (engine == nullptr)
            return YOKKO_AUDIO_INVALID_ARGUMENT;

        engine->implementation.report_callback_timing(
            duration_microseconds,
            budget_microseconds,
            interval_microseconds);
        return YOKKO_AUDIO_OK;
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_get_status(
        const yokko_audio_engine* engine,
        yokko_audio_status* status)
    {
        if (engine == nullptr || status == nullptr)
            return YOKKO_AUDIO_INVALID_ARGUMENT;

        if (status->struct_size < sizeof(yokko_audio_status))
            return YOKKO_AUDIO_INVALID_ARGUMENT;

        engine->implementation.get_status(*status);
        return YOKKO_AUDIO_OK;
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_open_wasapi(
        yokko_audio_engine* engine,
        const yokko_audio_output_config* config,
        yokko_audio_output_status* status)
    {
        if (engine == nullptr || config == nullptr || status == nullptr)
            return YOKKO_AUDIO_INVALID_ARGUMENT;
        if (config->struct_size < sizeof(yokko_audio_output_config)
            || status->struct_size < sizeof(yokko_audio_output_status))
            return YOKKO_AUDIO_INVALID_ARGUMENT;
        if (config->backend != YOKKO_AUDIO_BACKEND_WASAPI_SHARED
            && config->backend != YOKKO_AUDIO_BACKEND_WASAPI_EXCLUSIVE)
            return YOKKO_AUDIO_INVALID_ARGUMENT;

        return engine->implementation.open_wasapi(*config, *status);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_open_wasapi_checked(
        yokko_audio_engine* engine,
        const yokko_audio_output_config* config,
        yokko_audio_output_status* status,
        void* cancel_event,
        const uint32_t max_period_us,
        const uint32_t verified_frames)
    {
        if (!engine || !config || !status || !cancel_event || max_period_us == 0
            || config->struct_size < sizeof(*config) || status->struct_size < sizeof(*status)
            || config->backend != YOKKO_AUDIO_BACKEND_WASAPI_EXCLUSIVE
            || config->preferred_buffer_frames != 0)
            return YOKKO_AUDIO_INVALID_ARGUMENT;

        const yokko::audio::WasapiCheck check{cancel_event, max_period_us, verified_frames};
        return engine->implementation.open_wasapi(*config, *status, &check);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_open_asio(
        yokko_audio_engine* engine,
        const yokko_audio_output_config* config,
        yokko_audio_output_status* status)
    {
        if (engine == nullptr || config == nullptr || status == nullptr)
            return YOKKO_AUDIO_INVALID_ARGUMENT;
        if (config->struct_size < sizeof(yokko_audio_output_config)
            || status->struct_size < sizeof(yokko_audio_output_status))
            return YOKKO_AUDIO_INVALID_ARGUMENT;
        if (config->backend != YOKKO_AUDIO_BACKEND_ASIO)
            return YOKKO_AUDIO_INVALID_ARGUMENT;

        return engine->implementation.open_asio(*config, *status);
    }

    yokko_audio_result YOKKO_AUDIO_CALL yokko_audio_open_mobile(
        yokko_audio_engine* engine, const yokko_audio_output_config* config, yokko_audio_output_status* status)
    {
        if (!engine || !config || !status || config->struct_size < sizeof(*config)
            || status->struct_size < sizeof(*status) || config->backend != YOKKO_AUDIO_BACKEND_MOBILE)
            return YOKKO_AUDIO_INVALID_ARGUMENT;
        return engine->implementation.open_mobile(*config, *status);
    }

    void YOKKO_AUDIO_CALL yokko_audio_close_output(yokko_audio_engine* engine)
    {
        if (engine != nullptr)
            engine->implementation.close_output();
    }
}
