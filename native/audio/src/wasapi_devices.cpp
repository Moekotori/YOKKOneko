#define NOMINMAX
#include "wasapi_devices.hpp"
#include "yokko_audio.h"

#include <propkey.h>
#include <functiondiscoverykeys_devpkey.h>
#include <cwchar>

using Microsoft::WRL::ComPtr;
using yokko::audio::WasapiApartment;

namespace
{
    HRESULT create_enumerator(ComPtr<IMMDeviceEnumerator>& enumerator) noexcept
    {
        return CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&enumerator));
    }

    HRESULT collection(ComPtr<IMMDeviceEnumerator>& enumerator, ComPtr<IMMDeviceCollection>& devices) noexcept
    {
        const HRESULT result = create_enumerator(enumerator);
        return FAILED(result) ? result : enumerator->EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, &devices);
    }

    HRESULT default_id(IMMDeviceEnumerator& enumerator, LPWSTR& id) noexcept
    {
        ComPtr<IMMDevice> device;
        const HRESULT result = enumerator.GetDefaultAudioEndpoint(eRender, eConsole, &device);
        return FAILED(result) ? result : device->GetId(&id);
    }

    bool copy_id(wchar_t* output, uint32_t capacity, const wchar_t* id) noexcept
    {
        // A truncated endpoint ID must never identify a different device.
        return id && *id && std::wcslen(id) < capacity && wcscpy_s(output, capacity, id) == 0;
    }
}

HRESULT yokko::audio::activate_endpoint(const wchar_t* id, ComPtr<IMMDevice>& device,
    ComPtr<IAudioClient>& client, uint32_t& stage) noexcept
{
    stage = 1;
    ComPtr<IMMDeviceEnumerator> enumerator;
    HRESULT result = create_enumerator(enumerator);
    if (FAILED(result)) return result;
    stage = 2;
    result = id && *id ? enumerator->GetDevice(id, &device)
                        : enumerator->GetDefaultAudioEndpoint(eRender, eConsole, &device);
    if (FAILED(result)) return result;
    stage = 3;
    return device->Activate(__uuidof(IAudioClient), CLSCTX_ALL, nullptr,
        reinterpret_cast<void**>(client.GetAddressOf()));
}

extern "C"
{
    yokko_audio_result YOKKO_AUDIO_CALL
        yokko_audio_get_wasapi_default_id(wchar_t* id, uint32_t capacity)
    {
        if (!id || !capacity) return YOKKO_AUDIO_INVALID_ARGUMENT;
        *id = L'\0';
        WasapiApartment apartment;
        ComPtr<IMMDeviceEnumerator> enumerator;
        if (!apartment.ready() || FAILED(create_enumerator(enumerator))) return YOKKO_AUDIO_BACKEND_UNAVAILABLE;
        LPWSTR value = nullptr;
        const bool ok = SUCCEEDED(default_id(*enumerator.Get(), value)) && copy_id(id, capacity, value);
        CoTaskMemFree(value);
        return ok ? YOKKO_AUDIO_OK : YOKKO_AUDIO_BACKEND_UNAVAILABLE;
    }

    yokko_audio_result YOKKO_AUDIO_CALL
        yokko_audio_get_wasapi_mix_rate(const wchar_t* id, uint32_t* sample_rate)
    {
        if (!sample_rate) return YOKKO_AUDIO_INVALID_ARGUMENT;
        *sample_rate = 0;
        WasapiApartment apartment;
        ComPtr<IMMDevice> device;
        ComPtr<IAudioClient> client;
        uint32_t stage = 0;
        if (!apartment.ready() || FAILED(yokko::audio::activate_endpoint(id, device, client, stage)))
            return YOKKO_AUDIO_BACKEND_UNAVAILABLE;
        WAVEFORMATEX* format = nullptr;
        if (SUCCEEDED(client->GetMixFormat(&format)) && format)
            *sample_rate = format->nSamplesPerSec;
        CoTaskMemFree(format);
        return *sample_rate > 0 ? YOKKO_AUDIO_OK : YOKKO_AUDIO_BACKEND_UNAVAILABLE;
    }

    yokko_audio_result YOKKO_AUDIO_CALL
        yokko_audio_get_wasapi_device_count(uint32_t* count)
    {
        if (!count) return YOKKO_AUDIO_INVALID_ARGUMENT;
        *count = 0;
        WasapiApartment apartment;
        ComPtr<IMMDeviceEnumerator> enumerator;
        ComPtr<IMMDeviceCollection> devices;
        if (!apartment.ready() || FAILED(collection(enumerator, devices)) || FAILED(devices->GetCount(count)))
            return YOKKO_AUDIO_BACKEND_UNAVAILABLE;
        return YOKKO_AUDIO_OK;
    }

    yokko_audio_result YOKKO_AUDIO_CALL
        yokko_audio_get_wasapi_device_info(uint32_t index, wchar_t* id, uint32_t id_capacity,
            wchar_t* name, uint32_t name_capacity, uint32_t* is_default)
    {
        if (!id || !id_capacity || !name || !name_capacity || !is_default) return YOKKO_AUDIO_INVALID_ARGUMENT;
        *is_default = 0;
        WasapiApartment apartment;
        ComPtr<IMMDeviceEnumerator> enumerator;
        ComPtr<IMMDeviceCollection> devices;
        ComPtr<IMMDevice> device;
        ComPtr<IPropertyStore> properties;
        if (!apartment.ready() || FAILED(collection(enumerator, devices)) ||
            FAILED(devices->Item(index, &device)) || FAILED(device->OpenPropertyStore(STGM_READ, &properties)))
            return YOKKO_AUDIO_BACKEND_UNAVAILABLE;
        LPWSTR value = nullptr, preferred = nullptr;
        PROPVARIANT label;
        PropVariantInit(&label);
        const bool ok = SUCCEEDED(device->GetId(&value)) && copy_id(id, id_capacity, value)
            && SUCCEEDED(properties->GetValue(PKEY_Device_FriendlyName, &label))
            && label.vt == VT_LPWSTR && label.pwszVal;
        if (ok)
        {
            wcsncpy_s(name, name_capacity, label.pwszVal, _TRUNCATE);
            if (SUCCEEDED(default_id(*enumerator.Get(), preferred)) && preferred)
                *is_default = std::wcscmp(value, preferred) == 0 ? 1u : 0u;
        }
        PropVariantClear(&label);
        CoTaskMemFree(value);
        CoTaskMemFree(preferred);
        return ok ? YOKKO_AUDIO_OK : YOKKO_AUDIO_BACKEND_UNAVAILABLE;
    }
}
