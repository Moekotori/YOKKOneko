#include "stream.hpp"
#include <cstdio>

using namespace yokko::video;

extern "C" void* yokko_video_open(const char* path, yokko_video_info* info) {
    if (!path || !info) return nullptr;
    auto* file = std::fopen(path, "rb");
    if (!file) return nullptr;
    uint8_t head[5]{};
    auto count = std::fread(head, 1, sizeof(head), file);
    std::fclose(file);
    if (count != sizeof(head)) return nullptr;
    try {
        std::unique_ptr<Stream> stream;
        if (!head[0] && !head[1] && head[2] == 1 && head[3] == 0xba && (head[4] & 0xf0) == 0x20)
            stream = open_mpeg(path);
#if defined(__ANDROID__) || defined(__APPLE__)
        if (!stream) stream = open_system(path);
#endif
        if (!stream) return nullptr;
        *info = stream->info;
        return stream.release();
    } catch (...) { return nullptr; }
}

extern "C" int yokko_video_seek(void* handle, double ms) {
    if (!handle || !std::isfinite(ms) || ms < 0 || ms > 86400000) return 0;
    try { return static_cast<Stream*>(handle)->seek(ms) ? 1 : 0; }
    catch (...) { return 0; }
}

extern "C" int yokko_video_read(void* handle, uint8_t* pixels, int32_t bytes, double* time, double* duration) {
    auto* stream = static_cast<Stream*>(handle);
    if (!stream || !pixels || !time || !duration || bytes != stream->info.width * stream->info.height * 4)
        return -1;
    try { return stream->read(pixels, *time, *duration); }
    catch (...) { return -1; }
}

extern "C" void yokko_video_close(void* handle) { delete static_cast<Stream*>(handle); }
