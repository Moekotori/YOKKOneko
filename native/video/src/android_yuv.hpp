#pragma once
#include "yokko_video.h"
#include <media/NdkImage.h>

namespace yokko::video {
bool copy_yuv(AImage* image, const yokko_video_info& info, uint8_t* bgrx, bool hd, bool full);
}
