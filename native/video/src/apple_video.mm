#include "stream.hpp"
#import <AVFoundation/AVFoundation.h>
#import <CoreVideo/CoreVideo.h>
#include <cstring>

namespace yokko::video {
// Video-only reader, confined to the same worker as its pixel buffers. Rebuild
// the reader on a seek without touching the application's AVAudioSession.
class AppleVideo final : public Stream {
    AVURLAsset* asset = nil;
    AVAssetTrack* track = nil;
    AVAssetReader* reader = nil;
    AVAssetReaderTrackOutput* output = nil;
    double step = 1000.0 / 30;
    int rotation = 0;

    bool copy(CVPixelBufferRef buffer, uint8_t* pixels) const {
        if (!buffer || CVPixelBufferGetPixelFormatType(buffer) != kCVPixelFormatType_32BGRA) return false;
        int w = int(CVPixelBufferGetWidth(buffer)), h = int(CVPixelBufferGetHeight(buffer));
        if (w <= 0 || h <= 0 || w > 8192 || h > 8192 ||
            CVPixelBufferLockBaseAddress(buffer, kCVPixelBufferLock_ReadOnly) != kCVReturnSuccess) return false;
        const auto* data = static_cast<const uint8_t*>(CVPixelBufferGetBaseAddress(buffer));
        const size_t stride = CVPixelBufferGetBytesPerRow(buffer);
        bool valid = data && stride >= size_t(w) * 4;
        if (valid && rotation == 0 && w == info.width && h == info.height) {
            for (int y = 0; y < h; ++y)
                std::memcpy(pixels + y * w * 4, data + y * stride, w * 4);
        } else if (valid) {
            for (int y = 0; y < info.height; ++y) {
                for (int x = 0; x < info.width; ++x) {
                    int sx = rotation & 1 ? y * w / info.height : x * w / info.width;
                    int sy = rotation & 1 ? x * h / info.width : y * h / info.height;
                    if (rotation == 2 || rotation == 3) sx = w - 1 - sx;
                    if (rotation == 1 || rotation == 2) sy = h - 1 - sy;
                    std::memcpy(pixels, data + sy * stride + sx * 4, 4);
                    pixels += 4;
                }
            }
        }
        CVPixelBufferUnlockBaseAddress(buffer, kCVPixelBufferLock_ReadOnly);
        return valid;
    }

public:
    ~AppleVideo() override {
        @autoreleasepool {
            if (reader.status == AVAssetReaderStatusReading) [reader cancelReading];
            output = nil;
            reader = nil;
            track = nil;
            asset = nil;
        }
    }

    bool open(const char* path) {
        @autoreleasepool {
            NSString* local = [NSString stringWithUTF8String:path];
            if (!local.isAbsolutePath) return false;
            asset = [AVURLAsset URLAssetWithURL:[NSURL fileURLWithPath:local] options:nil];
            track = [asset tracksWithMediaType:AVMediaTypeVideo].firstObject;
            if (!track) return false;
            auto size = track.naturalSize;
            if (!(size.width > 0 && size.width <= 4096 && size.height > 0 && size.height <= 4096)) return false;
            auto matrix = track.preferredTransform;
            rotation = matrix.b > 0.5 ? 1 : matrix.b < -0.5 ? 3 : matrix.a < -0.5 ? 2 : 0;
            if (rotation & 1) std::swap(size.width, size.height);
            if (!dimensions(int(size.width), int(size.height), CMTimeGetSeconds(asset.duration) * 1000)) return false;
            if (track.nominalFrameRate >= 1 && track.nominalFrameRate <= 240) step = 1000.0 / track.nominalFrameRate;
            return seek(0);
        }
    }

    bool seek(double ms) override {
        @autoreleasepool {
            if (info.duration_ms > 0 && ms >= info.duration_ms) return false;
            if (reader.status == AVAssetReaderStatusReading) [reader cancelReading];
            reader = [[AVAssetReader alloc] initWithAsset:asset error:nullptr];
            if (!reader) return false;
            NSDictionary* settings = @{
                (__bridge NSString*)kCVPixelBufferPixelFormatTypeKey: @(kCVPixelFormatType_32BGRA)
            };
            output = [[AVAssetReaderTrackOutput alloc] initWithTrack:track outputSettings:settings];
            output.alwaysCopiesSampleData = NO;
            if (![reader canAddOutput:output]) return false;
            [reader addOutput:output];
            if (ms > 0) {
                CMTime start = CMTimeMakeWithSeconds(std::max(0.0, ms - step) / 1000, 60000);
                reader.timeRange = CMTimeRangeMake(start, kCMTimePositiveInfinity);
            }
            return [reader startReading];
        }
    }

    int read(uint8_t* pixels, double& time, double& duration) override {
        @autoreleasepool {
            CMSampleBufferRef sample = [output copyNextSampleBuffer];
            if (!sample) return reader.status == AVAssetReaderStatusCompleted ? 0 : -1;
            time = CMTimeGetSeconds(CMSampleBufferGetPresentationTimeStamp(sample)) * 1000;
            duration = CMTimeGetSeconds(CMSampleBufferGetDuration(sample)) * 1000;
            if (!std::isfinite(duration) || duration <= 0) duration = step;
            bool valid = std::isfinite(time) && copy(CMSampleBufferGetImageBuffer(sample), pixels);
            CFRelease(sample);
            return valid ? 1 : -1;
        }
    }
};

std::unique_ptr<Stream> open_system(const char* path) {
    auto video = std::make_unique<AppleVideo>();
    if (!video->open(path)) return {};
    return video;
}
}
