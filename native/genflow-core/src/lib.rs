//! Gen Flow native core (Rust).
//!
//! The hot, correctness-sensitive planning rules for a transfer live here so
//! the WinUI 3 shell, the web portal and any future client agree on them:
//! chunk sizing, parallel lane count, slug rules and size limits.
//! Exposed to C# over a small C ABI (`genflow_core.dll`); every export has a
//! pure-Rust twin that is unit-tested with `cargo test`.

use std::ffi::CStr;
use std::os::raw::c_char;

/// Chunk payload used on each WebRTC data channel (bytes).
pub const CHUNK_BYTES: u64 = 48 * 1024;
/// Never open more parallel data channels than this.
pub const MAX_LANES: u32 = 4;
/// Room / signal records are deleted after this many milliseconds (7 days).
pub const ROOM_TTL_MS: u64 = 7 * 24 * 60 * 60 * 1000;

/// Portal short-name rule shared with the C# wizard: 3-31 chars,
/// lowercase letters, digits and hyphens, starting with a letter or digit.
pub fn validate_slug(slug: &str) -> bool {
    let bytes = slug.as_bytes();
    if bytes.len() < 3 || bytes.len() > 31 {
        return false;
    }
    if !bytes[0].is_ascii_alphanumeric() {
        return false;
    }
    bytes
        .iter()
        .all(|b| b.is_ascii_lowercase() || b.is_ascii_digit() || *b == b'-')
}

/// Number of chunks a file of `size` bytes is split into (at least 1).
pub fn chunk_count(size: u64) -> u64 {
    if size == 0 {
        1
    } else {
        size.div_ceil(CHUNK_BYTES)
    }
}

/// Parallel lanes for a transfer: one per file, capped, at least 1.
pub fn lane_count(file_count: u32) -> u32 {
    file_count.clamp(1, MAX_LANES)
}

/// Clamp a user-entered per-file limit (MB) to the supported 1 MB..=10 GB.
pub fn clamp_max_mb(mb: i64) -> i64 {
    mb.clamp(1, 10_240)
}

// ---- C ABI for the WinUI 3 (C#) shell -------------------------------------

/// Returns 1 when `slug` (NUL-terminated UTF-8) is a valid portal slug.
#[no_mangle]
pub extern "C" fn gf_validate_slug(slug: *const c_char) -> i32 {
    if slug.is_null() {
        return 0;
    }
    let Ok(s) = unsafe { CStr::from_ptr(slug) }.to_str() else {
        return 0;
    };
    validate_slug(s) as i32
}

#[no_mangle]
pub extern "C" fn gf_chunk_count(size: u64) -> u64 {
    chunk_count(size)
}

#[no_mangle]
pub extern "C" fn gf_lane_count(file_count: u32) -> u32 {
    lane_count(file_count)
}

#[no_mangle]
pub extern "C" fn gf_clamp_max_mb(mb: i64) -> i64 {
    clamp_max_mb(mb)
}

#[no_mangle]
pub extern "C" fn gf_room_ttl_ms() -> u64 {
    ROOM_TTL_MS
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn slug_rules() {
        assert!(validate_slug("benim-portalim"));
        assert!(validate_slug("a1-2"));
        assert!(!validate_slug("ab"));
        assert!(!validate_slug("-abc"));
        assert!(!validate_slug("Abc"));
        assert!(!validate_slug("a_b"));
        assert!(!validate_slug(&"a".repeat(32)));
    }

    #[test]
    fn chunks_round_up() {
        assert_eq!(chunk_count(0), 1);
        assert_eq!(chunk_count(1), 1);
        assert_eq!(chunk_count(CHUNK_BYTES), 1);
        assert_eq!(chunk_count(CHUNK_BYTES + 1), 2);
        assert_eq!(chunk_count(250 * 1024 * 1024), 5462);
    }

    #[test]
    fn lanes_are_capped() {
        assert_eq!(lane_count(0), 1);
        assert_eq!(lane_count(2), 2);
        assert_eq!(lane_count(99), MAX_LANES);
    }

    #[test]
    fn limits_clamp() {
        assert_eq!(clamp_max_mb(0), 1);
        assert_eq!(clamp_max_mb(250), 250);
        assert_eq!(clamp_max_mb(999_999), 10_240);
    }
}
