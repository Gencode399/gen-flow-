// Gen Flow native layer (C++): file fingerprinting used to stamp every
// generated portal package with an integrity value (genflow.json).
#define GENFLOW_NATIVE_EXPORTS
#include "genflow_native.h"

#include <array>
#include <cstdio>

namespace {

constexpr std::array<uint32_t, 256> MakeCrcTable() {
    std::array<uint32_t, 256> table{};
    for (uint32_t i = 0; i < 256; ++i) {
        uint32_t c = i;
        for (int k = 0; k < 8; ++k)
            c = (c & 1u) ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
        table[i] = c;
    }
    return table;
}

constexpr auto kCrcTable = MakeCrcTable();

uint32_t Crc32Update(uint32_t crc, const uint8_t* data, size_t len) {
    crc = ~crc;
    for (size_t i = 0; i < len; ++i)
        crc = kCrcTable[(crc ^ data[i]) & 0xFFu] ^ (crc >> 8);
    return ~crc;
}

} // namespace

extern "C" {

uint32_t gf_crc32(const uint8_t* data, size_t len) {
    if (data == nullptr) return 0;
    return Crc32Update(0, data, len);
}

uint32_t gf_crc32_file(const wchar_t* path, int* ok) {
    if (ok) *ok = 0;
    if (path == nullptr) return 0;

    FILE* file = nullptr;
    if (_wfopen_s(&file, path, L"rb") != 0 || file == nullptr) return 0;

    std::array<uint8_t, 1 << 20> buffer{};
    uint32_t crc = 0;
    size_t read = 0;
    while ((read = fread(buffer.data(), 1, buffer.size(), file)) > 0)
        crc = Crc32Update(crc, buffer.data(), read);

    const bool failed = ferror(file) != 0;
    fclose(file);
    if (failed) return 0;
    if (ok) *ok = 1;
    return crc;
}

uint64_t gf_fnv1a64(const uint8_t* data, size_t len) {
    if (data == nullptr) return 0;
    uint64_t hash = 1469598103934665603ull;
    for (size_t i = 0; i < len; ++i) {
        hash ^= data[i];
        hash *= 1099511628211ull;
    }
    return hash;
}

} // extern "C"
