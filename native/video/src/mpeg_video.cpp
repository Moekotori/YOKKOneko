#include "stream.hpp"
#include <cstdio>
#include <cstdlib>
#include <cstring>
#define PL_MPEG_IMPLEMENTATION
#include "pl_mpeg.h"

namespace yokko::video {
class MpegVideo final : public Stream {
    plm_t* file = nullptr;
    plm_frame_t* pending = nullptr;
    double step = 0;
public:
    ~MpegVideo() override { if (file) plm_destroy(file); }

    bool open(const char* path) {
        file = plm_create_with_filename(path);
        if (!file) return false;
        plm_set_audio_enabled(file, 0);
        const int width = plm_get_width(file), height = plm_get_height(file);
        double fps = plm_get_framerate(file);
        if (width < 2 || height < 2 || width > 1280 || height > 720 || (width | height) & 1 ||
            !(fps >= 1 && fps <= 240)) return false;
        step = 1000 / fps;
        double seconds = plm_get_duration(file);
        return dimensions(width, height, seconds > 0 ? seconds * 1000 + step : 0);
    }

    bool seek(double ms) override {
        pending = nullptr;
        if (ms <= 0) { plm_rewind(file); return true; }
        if (info.duration_ms > 0 && ms >= info.duration_ms) return false;
        pending = plm_seek_frame(file, ms / 1000, 0);
        if (!pending && ms < 2000) { plm_rewind(file); return true; }
        return pending != nullptr;
    }

    int read(uint8_t* pixels, double& time, double& duration) override {
        auto* frame = pending ? pending : plm_decode_video(file);
        pending = nullptr;
        if (!frame) return 0;
        if (int(frame->width) != info.width || int(frame->height) != info.height) return -1;
        plm_frame_to_bgra(frame, pixels, info.width * 4);
        time = std::max(0.0, frame->time * 1000);
        duration = step;
        return 1;
    }
};

std::unique_ptr<Stream> open_mpeg(const char* path) {
    auto stream = std::make_unique<MpegVideo>();
    if (!stream->open(path)) return {};
    return stream;
}
}
