#pragma once
#include <cstdint>

struct FrameInfo {
    uint32_t width;
    uint32_t height;
    uint64_t frames;
    uint64_t clocks;
    uint64_t instructions;
    uint32_t audio_samples;
};

extern "C" {
void* de_runtime_open(const char* path);
void de_runtime_close(void* session);
const char* de_runtime_error(void* session);
int de_runtime_frame(void* session, const uint8_t* input, uint32_t* pixels,
                     uint32_t pixel_capacity, int16_t* audio,
                     uint32_t audio_capacity, FrameInfo* info);
}
