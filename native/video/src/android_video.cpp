#include "stream.hpp"
#include "android_yuv.hpp"
#include <media/NdkImageReader.h>
#include <media/NdkMediaCodec.h>
#include <media/NdkMediaExtractor.h>
#include <cstring>
#include <fcntl.h>
#include <unistd.h>

namespace yokko::video {
class AndroidVideo final : public Stream {
    AMediaExtractor* extractor = nullptr;
    AMediaCodec* codec = nullptr;
    AImageReader* frames = nullptr;
    bool running = false, sentEnd = false, finished = false, hd = false, full = false;
    double step = 1000.0 / 30;

    void color(AMediaFormat* format) {
        int32_t value = 0;
        if (AMediaFormat_getInt32(format, "color-standard", &value)) hd = value == 1;
        if (AMediaFormat_getInt32(format, "color-range", &value)) full = value == 1;
    }

    bool configure(AMediaFormat* format, const char* mime, size_t track) {
        int32_t width = 0, height = 0, fps = 0;
        int64_t length = 0;
        AMediaFormat_getInt64(format, AMEDIAFORMAT_KEY_DURATION, &length);
        if (!AMediaFormat_getInt32(format, AMEDIAFORMAT_KEY_WIDTH, &width) ||
            !AMediaFormat_getInt32(format, AMEDIAFORMAT_KEY_HEIGHT, &height) ||
            !dimensions(width, height, length / 1000.0)) return false;
        if (AMediaFormat_getInt32(format, AMEDIAFORMAT_KEY_FRAME_RATE, &fps) && fps > 0 && fps <= 240)
            step = 1000.0 / fps;
        hd = height >= 720;
        color(format);
        codec = AMediaCodec_createDecoderByType(mime);
        ANativeWindow* window = nullptr;
        if (!codec || AMediaExtractor_selectTrack(extractor, track) != AMEDIA_OK ||
            AImageReader_new(width, height, AIMAGE_FORMAT_YUV_420_888, 2, &frames) != AMEDIA_OK ||
            AImageReader_getWindow(frames, &window) != AMEDIA_OK ||
            AMediaCodec_configure(codec, format, window, nullptr, 0) != AMEDIA_OK ||
            AMediaCodec_start(codec) != AMEDIA_OK) return false;
        running = true;
        return true;
    }

    bool feed() {
        if (sentEnd) return true;
        ssize_t id = AMediaCodec_dequeueInputBuffer(codec, 0);
        if (id < 0) return id == AMEDIACODEC_INFO_TRY_AGAIN_LATER;
        size_t capacity = 0;
        uint8_t* buffer = AMediaCodec_getInputBuffer(codec, id, &capacity);
        if (!buffer || !capacity) return false;
        auto size = AMediaExtractor_readSampleData(extractor, buffer, capacity);
        if (size < 0) {
            sentEnd = true;
            return AMediaCodec_queueInputBuffer(codec, id, 0, 0, 0, AMEDIACODEC_BUFFER_FLAG_END_OF_STREAM) == AMEDIA_OK;
        }
        if (size_t(size) > capacity) return false;
        int64_t pts = std::max<int64_t>(0, AMediaExtractor_getSampleTime(extractor));
        if (AMediaCodec_queueInputBuffer(codec, id, 0, size, pts, 0) != AMEDIA_OK) return false;
        AMediaExtractor_advance(extractor);
        return true;
    }

    bool copy(uint8_t* pixels) {
        // Only this worker releases output buffers. No callback may outlive the handle.
        for (int i = 0; i < 150; ++i) {
            AImage* image = nullptr;
            auto status = AImageReader_acquireNextImage(frames, &image);
            if (status == AMEDIA_OK && image) {
                bool valid = copy_yuv(image, info, pixels, hd, full);
                AImage_delete(image);
                return valid;
            }
            if (status != AMEDIA_IMGREADER_NO_BUFFER_AVAILABLE) return false;
            usleep(1000);
        }
        return false;
    }

public:
    ~AndroidVideo() override {
        if (running) AMediaCodec_stop(codec);
        if (codec) AMediaCodec_delete(codec);
        if (frames) AImageReader_delete(frames);
        if (extractor) AMediaExtractor_delete(extractor);
    }

    bool open(const char* path) {
        extractor = AMediaExtractor_new();
        if (!extractor) return false;
        int fd = ::open(path, O_RDONLY | O_CLOEXEC);
        if (fd < 0) return false;
        off_t length = lseek(fd, 0, SEEK_END);
        bool ok = length > 0 && AMediaExtractor_setDataSourceFd(extractor, fd, 0, length) == AMEDIA_OK;
        close(fd);
        if (!ok) return false;
        auto count = AMediaExtractor_getTrackCount(extractor);
        for (size_t i = 0; i < count; ++i) {
            std::unique_ptr<AMediaFormat, decltype(&AMediaFormat_delete)> format(
                AMediaExtractor_getTrackFormat(extractor, i), AMediaFormat_delete);
            const char* mime = nullptr;
            if (format && AMediaFormat_getString(format.get(), AMEDIAFORMAT_KEY_MIME, &mime) &&
                mime && !std::strncmp(mime, "video/", 6)) return configure(format.get(), mime, i);
        }
        return false;
    }

    bool seek(double ms) override {
        if (info.duration_ms > 0 && ms >= info.duration_ms) return false;
        sentEnd = finished = false;
        return AMediaCodec_flush(codec) == AMEDIA_OK &&
            AMediaExtractor_seekTo(extractor, int64_t(ms * 1000), AMEDIAEXTRACTOR_SEEK_PREVIOUS_SYNC) == AMEDIA_OK;
    }

    int read(uint8_t* pixels, double& time, double& duration) override {
        for (int attempt = 0; attempt < 240; ++attempt) {
            if (finished) return 0;
            if (!feed()) return -1;
            AMediaCodecBufferInfo out{};
            ssize_t id = AMediaCodec_dequeueOutputBuffer(codec, &out, 4000);
            if (id == AMEDIACODEC_INFO_OUTPUT_FORMAT_CHANGED) {
                if (auto* format = AMediaCodec_getOutputFormat(codec)) {
                    color(format);
                    AMediaFormat_delete(format);
                }
                continue;
            }
            if (id == AMEDIACODEC_INFO_TRY_AGAIN_LATER || id == AMEDIACODEC_INFO_OUTPUT_BUFFERS_CHANGED) continue;
            if (id < 0) return -1;
            finished = out.flags & AMEDIACODEC_BUFFER_FLAG_END_OF_STREAM;
            bool render = !(out.flags & AMEDIACODEC_BUFFER_FLAG_CODEC_CONFIG) && (!finished || out.size > 0);
            if (AMediaCodec_releaseOutputBuffer(codec, id, render) != AMEDIA_OK) return -1;
            if (!render) continue;
            if (!copy(pixels)) return -1;
            time = std::max(0.0, out.presentationTimeUs / 1000.0);
            duration = step;
            return 1;
        }
        return -1;
    }
};

std::unique_ptr<Stream> open_system(const char* path) {
    auto video = std::make_unique<AndroidVideo>();
    if (!video->open(path)) return {};
    return video;
}
}
