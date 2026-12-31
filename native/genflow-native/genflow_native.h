#pragma once
// Gen Flow native layer (C++): fast file fingerprinting for package integrity.
// Built as genflow_native.dll and consumed by the WinUI 3 app via P/Invoke.
// The managed fallback in C# produces identical values when the DLL is absent.

#include <cstdint>
#include <cstddef>

#ifdef GENFLOW_NATIVE_EXPORTS
#define GF_API __declspec(dllexport)
#else
#define GF_API __declspec(dllimport)
#endif

extern "C" {

// CRC-32 (IEEE 802.3, same polynomial as ZIP/PNG) of a memory buffer.
GF_API uint32_t gf_crc32(const uint8_t* data, size_t len);

// CRC-32 of a whole file, streamed in 1 MiB blocks so huge files never
// need to fit in memory. Returns 0 and sets *ok to 0 on read failure.
GF_API uint32_t gf_crc32_file(const wchar_t* path, int* ok);

// FNV-1a 64-bit hash of a memory buffer (fast package fingerprint).
GF_API uint64_t gf_fnv1a64(const uint8_t* data, size_t len);

} // extern "C"
