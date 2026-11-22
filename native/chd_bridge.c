#include <libchdr/chd.h>
#include <stdlib.h>
#include <stdio.h>
#include <string.h>
#include "de_portable.h"

typedef struct de_disc { FILE *file; chd_file *chd; } de_disc;
#define API DE_EXPORT

API int de_open(const de_path_char *path, de_disc **result) {
    if (!path || !result) return CHDERR_INVALID_PARAMETER;
    *result = NULL;
    de_disc *disc = calloc(1, sizeof(*disc));
    if (!disc) return CHDERR_OUT_OF_MEMORY;
#if DE_WINDOWS
    disc->file = _wfopen(path, L"rb");
#else
    disc->file = fopen(path, "rb");
#endif
    if (!disc->file) { free(disc); return CHDERR_FILE_NOT_FOUND; }
    chd_error error = chd_open_file(disc->file, CHD_OPEN_READ, NULL, &disc->chd);
    if (error != CHDERR_NONE) { fclose(disc->file); free(disc); return error; }
    *result = disc;
    return CHDERR_NONE;
}
API void de_close(de_disc *disc) {
    if (!disc) return;
    chd_close(disc->chd); fclose(disc->file); free(disc);
}
API uint64_t de_logical_bytes(de_disc *disc) { return chd_get_header(disc->chd)->logicalbytes; }
API uint32_t de_hunk_bytes(de_disc *disc) { return chd_get_header(disc->chd)->hunkbytes; }
API uint32_t de_unit_bytes(de_disc *disc) { return chd_get_header(disc->chd)->unitbytes; }
API void de_raw_sha1(de_disc *disc, uint8_t *out) { memcpy(out, chd_get_header(disc->chd)->rawsha1, 20); }
API int de_read(de_disc *disc, uint32_t index, uint8_t *out, uint32_t capacity) {
    if (!out || capacity < de_hunk_bytes(disc)) return CHDERR_INVALID_PARAMETER;
    return chd_read(disc->chd, index, out);
}
API int de_metadata(de_disc *disc, uint32_t index, char *out, uint32_t capacity) {
    uint32_t length = 0, tag = 0;
    if (!out || capacity < 2) return CHDERR_INVALID_PARAMETER;
    chd_error error = chd_get_metadata(disc->chd, 0, index, out, capacity - 1, &length, &tag, NULL);
    if (error != CHDERR_NONE) return error;
    if (length >= capacity) return CHDERR_INVALID_METADATA_SIZE;
    out[length] = 0;
    return CHDERR_NONE;
}
API const char *de_error(int code) { return chd_error_string((chd_error)code); }
