#pragma once

#include <Windows.h>
#include <audioclient.h>
#include <mmdeviceapi.h>
#include <wrl/client.h>
#include <cstdint>

namespace yokko::audio
{
    // Declare this before the COM references it owns. A caller performing
    // discovery can already have an apartment of another type.
    class WasapiApartment
    {
    public:
        WasapiApartment() noexcept : result_(CoInitializeEx(nullptr, COINIT_MULTITHREADED)) {}
        ~WasapiApartment() { if (SUCCEEDED(result_)) CoUninitialize(); }
        WasapiApartment(const WasapiApartment&) = delete;
        WasapiApartment& operator=(const WasapiApartment&) = delete;
        bool ready() const noexcept { return SUCCEEDED(result_) || result_ == RPC_E_CHANGED_MODE; }
    private:
        HRESULT result_;
    };

    HRESULT activate_endpoint(const wchar_t* id, Microsoft::WRL::ComPtr<IMMDevice>& device,
        Microsoft::WRL::ComPtr<IAudioClient>& client, uint32_t& stage) noexcept;
}
