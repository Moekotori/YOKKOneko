#pragma once
#include "yokko_video.h"
#include <algorithm>
#include <cmath>
#include <memory>

namespace yokko::video {
struct Stream {
    yokko_video_info info{};
    virtual ~Stream() = default;
    virtual bool seek(double ms) = 0;
    virtual int read(uint8_t* bgrx, double& time, double& duration) = 0;

    bool dimensions(int w, int h, double duration) {
        if (w <= 0 || h <= 0 || w > 4096 || h > 4096 || int64_t(w) * h > 4096 * 2160) return false;
        // Cap both GPU uploads and the three worker buffers on mobile.
        double scale = std::min({1.0, 1280.0 / w, 720.0 / h});
        info = {std::max(1, int(w * scale)), std::max(1, int(h * scale)), w, h,
                std::isfinite(duration) && duration > 0 ? duration : 0};
        return true;
    }
};

std::unique_ptr<Stream> open_mpeg(const char* path);
std::unique_ptr<Stream> open_system(const char* path);
}
