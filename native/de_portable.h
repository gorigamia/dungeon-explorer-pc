#pragma once
#if defined(_WIN32) || defined(_WIN64)
#define DE_WINDOWS 1
#define DE_EXPORT __declspec(dllexport)
#define DE_IMPORT __declspec(dllimport)
#define DE_LITERAL(text) L##text
#include <wchar.h>
typedef wchar_t de_path_char;
#else
#define DE_WINDOWS 0
#define DE_EXPORT __attribute__((visibility("default")))
#define DE_IMPORT
#define DE_LITERAL(text) text
typedef char de_path_char;
#endif

#ifdef __cplusplus
#include <filesystem>
inline std::filesystem::path de_path_of(const de_path_char* value) {
    return std::filesystem::path(value);
}
#endif
