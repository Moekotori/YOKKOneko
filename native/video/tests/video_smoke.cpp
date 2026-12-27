#include "yokko_video.h"
#include <cstdio>
#include <cmath>
#include <memory>
#include <vector>

// Input is the same silent 320x180 red-over-blue clip used by bga.gd.
int main(int argc, char** argv) {
    if (argc < 2) return 2;
    for (int i = 1; i < argc; ++i) {
        yokko_video_info info{};
        std::unique_ptr<void, decltype(&yokko_video_close)> video(yokko_video_open(argv[i], &info), yokko_video_close);
        if (!video || info.width != 320 || info.height != 180) {
            std::printf("open failed for %s (%d x %d)\n", argv[i], info.width, info.height);
            return 3;
        }
        std::vector<uint8_t> pixels(info.width * info.height * 4);
        double time = 0, duration = 0;
        if (yokko_video_read(video.get(), pixels.data(), 1, &time, &duration) != -1) return 4;
        for (int target : {-1, 650, 220, 0}) {
            if (target >= 0 && !yokko_video_seek(video.get(), target)) return 5;
            for (int n = 0; n < 90; ++n) {
                int result = yokko_video_read(video.get(), pixels.data(), int(pixels.size()), &time, &duration);
                if (result != 1 || !(duration > 0)) {
                    std::printf("read failed target=%d, result=%d\n", target, result);
                    return 6;
                }
                if (time + duration > target) break;
            }
            int top = 4 * (45 * info.width + 160), bottom = 4 * (135 * info.width + 160);
            std::printf("%s target=%d ms result=%.2f ms topR=%d bottomB=%d\n",
                argv[i], target, time, pixels[top + 2], pixels[bottom]);
            if (std::abs(time - std::max(target, 0)) > duration + 1 || pixels[top + 2] < 210 ||
                pixels[top] > 50 || pixels[bottom] < 210 || pixels[bottom + 2] > 50) return 7;
        }
    }
    return 0;
}
