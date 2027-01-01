#pragma once
#include <stdint.h>

#if defined(__GNUC__)
#define YOKKO_VIDEO_API __attribute__((visibility("default")))
#else
#define YOKKO_VIDEO_API
#endif

#ifdef __cplusplus
extern "C" {
#endif
typedef struct yokko_video_info {
    int32_t width, height, source_width, source_height;
    double duration_ms;
} yokko_video_info;

// One handle per worker. The caller provides tightly packed, top-down BGRX.
YOKKO_VIDEO_API void* yokko_video_open(const char* path_utf8, yokko_video_info* info);
YOKKO_VIDEO_API int yokko_video_seek(void* handle, double ms);
// 1 = frame, 0 = end of stream, -1 = unusable media.
YOKKO_VIDEO_API int yokko_video_read(void* handle, uint8_t* bgrx, int32_t bytes, double* time_ms, double* duration_ms);
YOKKO_VIDEO_API void yokko_video_close(void* handle);
#ifdef __cplusplus
}
#endif
