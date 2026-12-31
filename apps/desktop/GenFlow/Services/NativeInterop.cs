using System.Runtime.InteropServices;

namespace GenFlow.Services;

/// <summary>
/// Bridges to the native layers shipped next to the exe:
/// Rust (<c>genflow_core.dll</c>) for transfer planning/validation rules and
/// C++ (<c>genflow_native.dll</c>) for fast file fingerprinting.
/// Every call is optional — when a DLL is missing the managed fallback
/// produces identical results, so the app works in any build flavour.
/// </summary>
public static class NativeInterop
{
    // ---- Rust core -------------------------------------------------------
    [DllImport("genflow_core.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern int gf_validate_slug(string slug);

    [DllImport("genflow_core.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern ulong gf_chunk_count(ulong size);

    [DllImport("genflow_core.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint gf_lane_count(uint fileCount);

    // ---- C++ native ------------------------------------------------------
    [DllImport("genflow_native.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
    private static extern uint gf_crc32_file(string path, out int ok);

    public static bool RustAvailable => File.Exists(Path.Combine(AppContext.BaseDirectory, "genflow_core.dll"));
    public static bool NativeAvailable => File.Exists(Path.Combine(AppContext.BaseDirectory, "genflow_native.dll"));

    /// <summary>Slug rule from the Rust core; null when the DLL is absent.</summary>
    public static bool? ValidateSlug(string slug)
    {
        if (!RustAvailable) return null;
        try { return gf_validate_slug(slug) == 1; }
        catch { return null; }
    }

    public static ulong ChunkCount(ulong size)
    {
        if (RustAvailable)
        {
            try { return gf_chunk_count(size); } catch { /* fall through */ }
        }
        const ulong chunk = 48 * 1024;
        return size == 0 ? 1 : (size + chunk - 1) / chunk;
    }

    public static uint LaneCount(uint fileCount)
    {
        if (RustAvailable)
        {
            try { return gf_lane_count(fileCount); } catch { /* fall through */ }
        }
        return Math.Clamp(fileCount, 1, 4);
    }

    /// <summary>CRC-32 of a file: C++ streamed reader, managed fallback.</summary>
    public static (uint crc, string engine) Crc32File(string path)
    {
        if (NativeAvailable)
        {
            try
            {
                var crc = gf_crc32_file(path, out var ok);
                if (ok == 1) return (crc, "cpp");
            }
            catch { /* fall through */ }
        }
        return (ManagedCrc32(path), "managed");
    }

    // IEEE CRC-32, identical polynomial to the C++ implementation.
    private static readonly uint[] CrcTable = BuildCrcTable();

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            var c = i;
            for (var k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[i] = c;
        }
        return table;
    }

    private static uint ManagedCrc32(string path)
    {
        uint crc = 0xFFFFFFFFu;
        using var stream = File.OpenRead(path);
        var buffer = new byte[1 << 20];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            for (var i = 0; i < read; i++)
                crc = CrcTable[(crc ^ buffer[i]) & 0xFF] ^ (crc >> 8);
        return ~crc;
    }
}
