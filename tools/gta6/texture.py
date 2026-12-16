"""ETPF texture format table, Xbox Scarlett block detiling, DX10 DDS builder, and BC1/BC4/BC5 software decode."""

from __future__ import annotations

import struct
import zlib
from dataclasses import dataclass
from typing import Optional, Tuple

import numpy as np
from PIL import Image

from .addrlib import compute_thin_block_dim, detile_2d, select_scarlett_swizzle
from .bcpack import BcpackError, decode_bcpack
from .rpf9 import EtpfEntry, read_etpf_chunks

DXGI_BC1_UNORM = 71
DXGI_BC3_UNORM = 77
DXGI_BC4_UNORM = 80
DXGI_BC5_UNORM = 83
DXGI_BC6H_UF16 = 95
DXGI_BC7_UNORM = 98


@dataclass(frozen=True)
class FormatInfo:
    dxgi: int
    block_bytes: int
    kind: str  # 'BC1' | 'BC3' | 'BC4' | 'BC5' | 'BC6H' | 'BC7'
    role_hint: str


FORMAT_TABLE = {
    0x238: FormatInfo(DXGI_BC1_UNORM, 8, "BC1", "albedo_or_mask"),
    0x239: FormatInfo(DXGI_BC1_UNORM, 8, "BC1", "albedo_or_mask"),
    0x23B: FormatInfo(DXGI_BC1_UNORM, 8, "BC1", "albedo_or_mask"),
    0x240: FormatInfo(DXGI_BC1_UNORM, 8, "BC1", "albedo_or_mask"),
    0x241: FormatInfo(DXGI_BC1_UNORM, 8, "BC1", "albedo_or_mask"),
    0x243: FormatInfo(DXGI_BC1_UNORM, 8, "BC1", "albedo_or_mask"),
    0x268: FormatInfo(DXGI_BC3_UNORM, 16, "BC3", "albedo_alpha"),
    0x269: FormatInfo(DXGI_BC3_UNORM, 16, "BC3", "albedo_alpha"),
    0x26B: FormatInfo(DXGI_BC3_UNORM, 16, "BC3", "albedo_alpha"),
    0x270: FormatInfo(DXGI_BC5_UNORM, 16, "BC5", "normal"),
    0x271: FormatInfo(DXGI_BC5_UNORM, 16, "BC5", "normal"),
    0x273: FormatInfo(DXGI_BC5_UNORM, 16, "BC5", "normal"),
    0x280: FormatInfo(DXGI_BC4_UNORM, 8, "BC4", "mask_or_roughness"),
    0x281: FormatInfo(DXGI_BC4_UNORM, 8, "BC4", "mask_or_roughness"),
    0x283: FormatInfo(DXGI_BC4_UNORM, 8, "BC4", "mask_or_roughness"),
    0x299: FormatInfo(DXGI_BC5_UNORM, 16, "BC5", "normal"),
    0x29B: FormatInfo(DXGI_BC5_UNORM, 16, "BC5", "normal"),
    0x2FB: FormatInfo(DXGI_BC6H_UF16, 16, "BC6H", "hdr_lightmap"),
    0x301: FormatInfo(DXGI_BC6H_UF16, 16, "BC6H", "hdr_lightmap"),
    0x310: FormatInfo(DXGI_BC7_UNORM, 16, "BC7", "albedo_or_detail"),
    0x311: FormatInfo(DXGI_BC7_UNORM, 16, "BC7", "albedo_or_detail"),
    0x313: FormatInfo(DXGI_BC7_UNORM, 16, "BC7", "albedo_or_detail"),
    0x318: FormatInfo(DXGI_BC7_UNORM, 16, "BC7", "albedo_or_detail"),
    0x319: FormatInfo(DXGI_BC7_UNORM, 16, "BC7", "albedo_or_detail"),
    0x31B: FormatInfo(DXGI_BC7_UNORM, 16, "BC7", "albedo_or_detail"),
}


def lookup_format(format_code: int, raw_len: int, width: int, height: int) -> FormatInfo:
    if format_code in FORMAT_TABLE:
        return FORMAT_TABLE[format_code]
    bw = max(1, (width + 3) // 4)
    bh = max(1, (height + 3) // 4)
    if raw_len == bw * bh * 8:
        return FormatInfo(DXGI_BC1_UNORM, 8, "BC1", "inferred_8b")
    return FormatInfo(DXGI_BC7_UNORM, 16, "BC7", "inferred_16b")


def detile_xbox_mip0(mip0: bytes, width: int, height: int, fmt: FormatInfo, tile_mode: int) -> bytes:
    """Detile an Xbox Scarlett (RDNA2 GFX10.3) BCn mip0 buffer into linear block order via addrlib."""
    sw = select_scarlett_swizzle(width, height, fmt.block_bytes, tile_mode, len(mip0))
    res = detile_2d(mip0, width, height, fmt.block_bytes, sw, block_texels=4)
    return res if res is not None else mip0


def build_dds_dx10(width: int, height: int, dxgi_format: int, mip0_data: bytes) -> bytes:
    hdr = bytearray(148)
    hdr[0:4] = b"DDS "
    struct.pack_into("<I", hdr, 4, 124)
    struct.pack_into("<I", hdr, 8, 0x1 | 0x2 | 0x4 | 0x1000)
    struct.pack_into("<I", hdr, 12, height)
    struct.pack_into("<I", hdr, 16, width)
    struct.pack_into("<I", hdr, 20, len(mip0_data))
    struct.pack_into("<I", hdr, 28, 1)
    struct.pack_into("<I", hdr, 76, 32)
    struct.pack_into("<I", hdr, 80, 4)
    hdr[84:88] = b"DX10"
    struct.pack_into("<I", hdr, 108, 0x1000)
    struct.pack_into("<I", hdr, 128, dxgi_format)
    struct.pack_into("<I", hdr, 132, 3)  # TEXTURE2D
    struct.pack_into("<I", hdr, 140, 1)  # arraySize
    return bytes(hdr) + mip0_data


def extract_etpf_dds(entry: EtpfEntry, is_console_tiled: bool = True) -> Tuple[Optional[bytes], Optional[FormatInfo], str]:
    """Extract and detile mip 0 from an ETPF entry (supports both zlib and Xbox BCPack BC1/3/4/5/6H/7).

    Returns (dds_bytes, format_info, status_msg).
    """
    chunks = read_etpf_chunks(entry)
    if not chunks:
        return None, None, "no_chunks"

    fmt_hint = lookup_format(entry.format_code, 0, entry.width, entry.height)
    bw = max(1, (entry.width + 3) // 4)
    bh = max(1, (entry.height + 3) // 4)
    tight_len = bw * bh * fmt_hint.block_bytes

    # Compute macro-tile padded mip0 size (in case height/width is non-multiple of tile size)
    sw_hint = select_scarlett_swizzle(entry.width, entry.height, fmt_hint.block_bytes, entry.tile_mode, 1 << 30)
    tw, th = compute_thin_block_dim(fmt_hint.block_bytes, sw_hint)
    padded_len = ((bw + tw - 1) // tw) * tw * ((bh + th - 1) // th) * th * fmt_hint.block_bytes

    def decode_one(comp_mode: int, raw: bytes, target_len: int) -> Tuple[Optional[bytes], str]:
        if comp_mode in (1, 3, 4, 5, 6, 7):
            bpe_bc = 8 if comp_mode in (1, 4) else 16
            tlen = (target_len // bpe_bc) * bpe_bc
            try:
                return decode_bcpack(comp_mode, raw, tlen), f"bcpack_bc{comp_mode}"
            except BcpackError:
                return None, "bcpack_err"
        if len(raw) >= 2 and raw[0] == 0x78:
            try:
                return zlib.decompress(raw), "zlib"
            except zlib.error:
                return None, "zlib_err"
        if comp_mode == 0 and len(raw) >= target_len:
            return raw[:target_len], "raw"
        return None, "none"

    mip0: Optional[bytes] = None
    used_codec = "none"
    max_rds_chunk = 4 * 1024 * 1024  # RDS5 splits mips > 4 MiB (e.g. 4096x4096) into 4 MiB slices
    if padded_len > max_rds_chunk:
        parts = (padded_len + max_rds_chunk - 1) // max_rds_chunk
        if len(chunks) >= parts:
            buf = bytearray()
            rem = padded_len
            ok = True
            for _, cm, raw in chunks[-parts:]:
                slen = min(max_rds_chunk, rem)
                part, cdc = decode_one(cm, raw, slen)
                if part is None or len(part) < slen:
                    ok = False
                    break
                buf.extend(part[:slen])
                used_codec = cdc + "_multi"
                rem -= slen
            if ok and len(buf) >= tight_len:
                mip0 = bytes(buf)

    if mip0 is None:
        for _, comp_mode, raw in reversed(chunks):
            dec: Optional[bytes] = None
            if comp_mode in (1, 3, 4, 5, 6, 7):
                bpe_bc = 8 if comp_mode in (1, 4) else 16
                target_tight = bw * bh * bpe_bc
                tw_c, th_c = compute_thin_block_dim(bpe_bc, sw_hint)
                target_pad = ((bw + tw_c - 1) // tw_c) * tw_c * ((bh + th_c - 1) // th_c) * th_c * bpe_bc
                for tlen in (target_pad, target_tight) if target_pad != target_tight else (target_tight,):
                    dec, cdc = decode_one(comp_mode, raw, tlen)
                    if dec is not None:
                        used_codec = cdc
                        break
            else:
                dec, cdc = decode_one(comp_mode, raw, tight_len)
                if dec is not None:
                    used_codec = cdc

            if dec is not None and (mip0 is None or len(dec) > len(mip0)):
                mip0 = dec
            if mip0 is not None and len(mip0) >= tight_len:
                break

    if mip0 is None:
        return None, fmt_hint, "decode_failed"

    fmt = lookup_format(entry.format_code, len(mip0), entry.width, entry.height)
    expected = bw * bh * fmt.block_bytes
    if len(mip0) < expected:
        return None, fmt, f"mip_size_mismatch(got={len(mip0)},exp={expected},codec={used_codec})"

    linear = detile_xbox_mip0(mip0, entry.width, entry.height, fmt, entry.tile_mode) if is_console_tiled else mip0[:expected]
    return build_dds_dx10(entry.width, entry.height, fmt.dxgi, linear), fmt, f"ok({used_codec})"


def decode_bc1_to_pil(linear: bytes, width: int, height: int) -> Image.Image:
    bw, bh = max(1, width // 4), max(1, height // 4)
    im = Image.new("RGB", (width, height))
    px = im.load()
    for by in range(bh):
        for bx in range(bw):
            off = (by * bw + bx) * 8
            if off + 8 > len(linear):
                continue
            c0, c1, bits = struct.unpack_from("<HHI", linear, off)
            r0, g0, b0 = ((c0 >> 11) & 31) * 8, ((c0 >> 5) & 63) * 4, (c0 & 31) * 8
            r1, g1, b1 = ((c1 >> 11) & 31) * 8, ((c1 >> 5) & 63) * 4, (c1 & 31) * 8
            if c0 > c1:
                pal = (
                    (r0, g0, b0),
                    (r1, g1, b1),
                    ((2 * r0 + r1) // 3, (2 * g0 + g1) // 3, (2 * b0 + b1) // 3),
                    ((r0 + 2 * r1) // 3, (g0 + 2 * g1) // 3, (b0 + 2 * b1) // 3),
                )
            else:
                pal = ((r0, g0, b0), (r1, g1, b1), ((r0 + r1) // 2, (g0 + g1) // 2, (b0 + b1) // 2), (0, 0, 0))
            for py in range(4):
                for pxx in range(4):
                    px[bx * 4 + pxx, by * 4 + py] = pal[(bits >> (2 * (py * 4 + pxx))) & 3]
    return im


def _decode_bc4_block(src: bytes, off: int) -> list:
    c0, c1 = src[off], src[off + 1]
    bits = int.from_bytes(src[off + 2 : off + 8], "little")
    if c0 > c1:
        pal = [c0, c1] + [((7 - k) * c0 + k * c1) // 7 for k in range(1, 7)]
    else:
        pal = [c0, c1] + [((5 - k) * c0 + k * c1) // 5 for k in range(1, 5)] + [0, 255]
    return [pal[(bits >> (3 * p)) & 7] for p in range(16)]


def decode_bc5_normal_to_pil(linear: bytes, width: int, height: int, flip_green: bool = True) -> Image.Image:
    bw, bh = max(1, width // 4), max(1, height // 4)
    arr = np.zeros((height, width, 3), dtype=np.uint8)
    for by in range(bh):
        for bx in range(bw):
            off = (by * bw + bx) * 16
            if off + 16 > len(linear):
                continue
            rb = _decode_bc4_block(linear, off)
            gb = _decode_bc4_block(linear, off + 8)
            for py in range(4):
                y = by * 4 + py
                if y >= height:
                    continue
                for pxx in range(4):
                    x = bx * 4 + pxx
                    if x >= width:
                        continue
                    idx = py * 4 + pxx
                    r = rb[idx]
                    g = (255 - gb[idx]) if flip_green else gb[idx]
                    nx = r / 127.5 - 1.0
                    ny = g / 127.5 - 1.0
                    nz = max(0.0, 1.0 - nx * nx - ny * ny) ** 0.5
                    arr[y, x, 0] = r
                    arr[y, x, 1] = g
                    arr[y, x, 2] = int(min(255, max(0, nz * 127.5 + 127.5)))
    return Image.fromarray(arr, mode="RGB")


def decode_bc4_to_pil(linear: bytes, width: int, height: int) -> Image.Image:
    bw, bh = max(1, width // 4), max(1, height // 4)
    arr = np.zeros((height, width), dtype=np.uint8)
    for by in range(bh):
        for bx in range(bw):
            off = (by * bw + bx) * 8
            if off + 8 > len(linear):
                continue
            blk = _decode_bc4_block(linear, off)
            for py in range(4):
                y = by * 4 + py
                if y >= height:
                    continue
                for pxx in range(4):
                    x = bx * 4 + pxx
                    if x >= width:
                        continue
                    arr[y, x] = blk[py * 4 + pxx]
    return Image.fromarray(arr, mode="L")


def extract_etpf_png_bytes(entry: EtpfEntry) -> Tuple[Optional[bytes], Optional[FormatInfo], str]:
    """Decode an ETPF entry (BC1, BC4, or BC5) directly to in-memory PNG bytes for glTF embedding."""
    import io

    dds, fmt, status = extract_etpf_dds(entry)
    if dds is None or fmt is None:
        return None, fmt, status
    linear = dds[148:]
    if fmt.kind == "BC1":
        im = decode_bc1_to_pil(linear, entry.width, entry.height)
    elif fmt.kind == "BC5":
        im = decode_bc5_normal_to_pil(linear, entry.width, entry.height, flip_green=True)
    elif fmt.kind == "BC4":
        im = decode_bc4_to_pil(linear, entry.width, entry.height)
    else:
        return None, fmt, f"unsupported_sw_decode({fmt.kind})"
    buf = io.BytesIO()
    im.save(buf, format="PNG")
    return buf.getvalue(), fmt, "ok"
