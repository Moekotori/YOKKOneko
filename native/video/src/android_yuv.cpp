#include "android_yuv.hpp"
#include <algorithm>

namespace yokko::video {
namespace {
struct Plane {
    uint8_t* data = nullptr;
    int row = 0, step = 0;
    bool load(AImage* image, int index, int right, int bottom) {
        int length = 0;
        return AImage_getPlaneData(image, index, &data, &length) == AMEDIA_OK && data &&
            AImage_getPlaneRowStride(image, index, &row) == AMEDIA_OK && row > 0 &&
            AImage_getPlanePixelStride(image, index, &step) == AMEDIA_OK && step > 0 &&
            int64_t(bottom - 1) * row + int64_t(right - 1) * step < length;
    }
};
uint8_t channel(int value) { return uint8_t(std::clamp((value + 128) >> 8, 0, 255)); }
}

bool copy_yuv(AImage* image, const yokko_video_info& info, uint8_t* pixels, bool hd, bool full) {
    AImageCropRect crop{};
    int format = 0;
    if (AImage_getFormat(image, &format) != AMEDIA_OK || format != AIMAGE_FORMAT_YUV_420_888 ||
        AImage_getCropRect(image, &crop) != AMEDIA_OK || crop.left < 0 || crop.top < 0 ||
        crop.right <= crop.left || crop.bottom <= crop.top || crop.right > 8192 || crop.bottom > 8192)
        return false;
    Plane y, u, v;
    const int cw = (crop.right + 1) / 2, ch = (crop.bottom + 1) / 2;
    if (!y.load(image, 0, crop.right, crop.bottom) || !u.load(image, 1, cw, ch) || !v.load(image, 2, cw, ch))
        return false;
    // YUV_420_888 can describe planar or interleaved chroma on different phones.
    const int red = hd ? (full ? 403 : 459) : (full ? 359 : 409);
    const int blue = hd ? (full ? 475 : 541) : (full ? 454 : 516);
    const int gu = hd ? (full ? 48 : 55) : (full ? 88 : 100);
    const int gv = hd ? (full ? 120 : 136) : (full ? 183 : 208);
    for (int row = 0; row < info.height; ++row) {
        int sy = crop.top + (row * (crop.bottom - crop.top)) / info.height;
        auto* luma = y.data + sy * y.row;
        auto* cb = u.data + (sy / 2) * u.row;
        auto* cr = v.data + (sy / 2) * v.row;
        for (int col = 0; col < info.width; ++col) {
            int sx = crop.left + (col * (crop.right - crop.left)) / info.width;
            int light = (int(luma[sx * y.step]) - (full ? 0 : 16)) * (full ? 256 : 298);
            int b = int(cb[(sx / 2) * u.step]) - 128;
            int r = int(cr[(sx / 2) * v.step]) - 128;
            *pixels++ = channel(light + blue * b);
            *pixels++ = channel(light - gu * b - gv * r);
            *pixels++ = channel(light + red * r);
            *pixels++ = 255;
        }
    }
    return true;
}
}
