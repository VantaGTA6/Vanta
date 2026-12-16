"""AMD RDNA2 (GFX10.3) texture addressing & detiling library (addrlib).

Ported from AMD addrlib / VIctory `victory-formats/src/texture.rs` (MIT License).
Supports LINEAR, SW_256B_S/D, SW_4KB_S/D, SW_64KB_S/D, mip placement and mip tails.
"""

from __future__ import annotations

from dataclasses import dataclass
from typing import Dict, List, Optional, Tuple

import numpy as np

# GFX10 Swizzle modes (ADDR_SW_* values)
SW_LINEAR = 0
SW_256B_S = 1
SW_256B_D = 2
SW_4KB_S = 5
SW_4KB_D = 6
SW_64KB_S = 9
SW_64KB_D = 10

_BLOCK_LOG2 = {
    SW_LINEAR: 0,
    SW_256B_S: 8,
    SW_256B_D: 8,
    SW_4KB_S: 12,
    SW_4KB_D: 12,
    SW_64KB_S: 16,
    SW_64KB_D: 16,
}

# 256-byte micro-tile bit patterns by [kind (0=S, 1=D)][element_log2 (0..4)]
_MICRO: Tuple[Tuple[str, ...], Tuple[str, ...]] = (
    (
        "x0x1x2x3y0y1y2y3",
        "--x0x1x2y0y1y2x3",
        "----x0x1y0y1y2x2",
        "------x0y0y1x1x2",
        "--------y0y1x0x1",
    ),
    (
        "x0x1x2y1y0y2x3y3",
        "--x0x1x2y0y1y2x3",
        "----x0x1y0y1x2y2",
        "------x0y0x1x2y1",
        "--------x0y0x1y1",
    ),
)

_BLOCK_256_2D = ((16, 16), (16, 8), (8, 8), (8, 4), (4, 4))

_PATTERN_CACHE: Dict[Tuple[int, int, int], Tuple[np.ndarray, np.ndarray]] = {}


def _get_pattern(kind: int, elem_log2: int, block_log2: int) -> Tuple[np.ndarray, np.ndarray]:
    key = (kind, elem_log2, block_log2)
    cached = _PATTERN_CACHE.get(key)
    if cached is not None:
        return cached

    micro = _MICRO[kind][elem_log2]
    x_bits: List[int] = []
    y_bits: List[int] = []
    for bit in range(8):
        ax = micro[2 * bit]
        idx = micro[2 * bit + 1]
        if ax == "x":
            i = ord(idx) - ord("0")
            while len(x_bits) <= i:
                x_bits.append(0)
            x_bits[i] = bit
        elif ax == "y":
            i = ord(idx) - ord("0")
            while len(y_bits) <= i:
                y_bits.append(0)
            y_bits[i] = bit

    # Higher bits above 256B alternate Y, X
    for bit in range(8, block_log2):
        if (bit - 8) % 2 == 0:
            y_bits.append(bit)
        else:
            x_bits.append(bit)

    def spread(bits: List[int]) -> np.ndarray:
        c = np.arange(1 << len(bits), dtype=np.uint32)
        out = np.zeros_like(c)
        for i, to in enumerate(bits):
            out |= ((c >> i) & 1) << to
        return out

    pat = (spread(x_bits), spread(y_bits))
    _PATTERN_CACHE[key] = pat
    return pat


def compute_thin_block_dim(element_bytes: int, swizzle: int) -> Tuple[int, int]:
    """Return macro-tile (block_w, block_h) in elements (4x4 blocks for BCn)."""
    block_log2 = _BLOCK_LOG2[swizzle]
    if block_log2 == 0:
        return (256 // element_bytes, 1)
    elem_log2 = element_bytes.bit_length() - 1
    elems_log2 = block_log2 - elem_log2
    w_log2 = (elems_log2 + 1) // 2
    return (1 << w_log2, 1 << (elems_log2 - w_log2))


def detile_2d(
    data: bytes,
    width: int,
    height: int,
    element_bytes: int,
    swizzle: int,
    block_texels: int = 4,
) -> Optional[bytes]:
    """Detile a single 2D mip (in RDNA2 GFX10.3 tiled layout) to tightly packed linear rows.

    Handles both exact-size and macro-tile-padded buffers automatically.
    """
    if swizzle == SW_LINEAR:
        return data
    block_log2 = _BLOCK_LOG2.get(swizzle)
    if not block_log2:
        return None

    bw_el = max(1, (width + block_texels - 1) // block_texels)
    bh_el = max(1, (height + block_texels - 1) // block_texels)
    tile_w, tile_h = compute_thin_block_dim(element_bytes, swizzle)

    # Padded macro-tile grid dimensions
    pitch_el = ((bw_el + tile_w - 1) // tile_w) * tile_w
    rows_el = ((bh_el + tile_h - 1) // tile_h) * tile_h
    needed_bytes = pitch_el * rows_el * element_bytes
    if len(data) < needed_bytes:
        return None

    elem_log2 = element_bytes.bit_length() - 1
    kind = 1 if swizzle in (SW_256B_D, SW_4KB_D, SW_64KB_D) else 0
    x_pat, y_pat = _get_pattern(kind, elem_log2, block_log2)

    # Element-index patterns (divide byte offset by element_bytes)
    x_pat_el = (x_pat >> elem_log2).astype(np.int64)
    y_pat_el = (y_pat >> elem_log2).astype(np.int64)
    tile_elems = 1 << (block_log2 - elem_log2)
    tiles_x = pitch_el // tile_w

    xs = np.arange(bw_el, dtype=np.int64)
    ys = np.arange(bh_el, dtype=np.int64)
    col_off = (xs // tile_w) * tile_elems + x_pat_el[xs % tile_w]
    row_off = (ys // tile_h) * (tiles_x * tile_elems) + y_pat_el[ys % tile_h]
    src_idx = (row_off[:, None] + col_off[None, :]).reshape(-1)

    src = np.frombuffer(data, dtype=np.uint8, count=needed_bytes).reshape(-1, element_bytes)
    return src[src_idx].tobytes()


def select_scarlett_swizzle(width: int, height: int, element_bytes: int, tile_mode: int, raw_len: int) -> int:
    """Select the RDNA2 swizzle mode for a GTA VI Xbox Scarlett ETPF mip."""
    bw = max(1, (width + 3) // 4)
    bh = max(1, (height + 3) // 4)

    def fits(sw: int) -> bool:
        tw, th = compute_thin_block_dim(element_bytes, sw)
        pw = ((bw + tw - 1) // tw) * tw
        ph = ((bh + th - 1) // th) * th
        return raw_len >= pw * ph * element_bytes

    # Verified live across Xbox Scarlett ETPF:
    # - tile_mode == 2: SW_4KB_S (4KB 16x16 for 16B/blk, 32x16 for 8B/blk)
    # - tile_mode == 0 (high-res 64KB): SW_64KB_D (16B/blk) / SW_64KB_S or D (8B/blk)
    # - tile_mode == 3 (medium BC1/BC4): SW_4KB_S
    if tile_mode == 2:
        if fits(SW_4KB_S):
            return SW_4KB_S
    elif tile_mode == 0:
        if element_bytes == 16 and bw >= 64 and bh >= 64 and fits(SW_64KB_D):
            return SW_64KB_D
        if element_bytes == 8 and bw >= 128 and bh >= 64 and fits(SW_64KB_D):
            return SW_64KB_D
        if fits(SW_4KB_S):
            return SW_4KB_S
    elif tile_mode == 3:
        if fits(SW_4KB_S):
            return SW_4KB_S

    # Generic size-based fallback
    if element_bytes == 16 and bw >= 64 and bh >= 64 and fits(SW_64KB_D):
        return SW_64KB_D
    if bw >= 16 and bh >= 16 and fits(SW_4KB_S):
        return SW_4KB_S
    return SW_LINEAR
