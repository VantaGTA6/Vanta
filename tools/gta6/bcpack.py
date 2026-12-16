"""Xbox Series DirectStorage BCPack software decompressor (BC1, BC3, BC4, BC5, BC6H, BC7).

Ported from Marvisak/VIctory `crates/victory-formats/src/bcpack.rs` (GPL-3.0-or-later).
Uses the constant rANS model, rank, BC7 control, and dictionary tables in `data/bcpack-tables.bin`.
"""

from __future__ import annotations

import os
import struct
from typing import List, Optional, Tuple

MODELS = 128
BUCKETS = 9
HISTORY = 256
DICTIONARY = 255
LOW = 1 << 24
ROUND_BYTES = 8

TABLES_SIZE = (
    MODELS * BUCKETS * 2
    + 256
    + 64
    + 256
    + 64
    + 64
    + 512 * 2
    + DICTIONARY * (6 + 16 + 8 + 32 + 2 + 16 + 4 + 32 + 25 + 33 + 50 + 66)
)

DEFAULT_TABLES_PATH = os.path.join(os.path.dirname(__file__), "data", "bcpack-tables.bin")


class BcpackError(ValueError):
    pass


# Precomputed bit-interleave & nibble tables for hot paths
_INTERLEAVE4 = [0] * 256
for _a in range(16):
    for _b in range(16):
        _sa = ((_a & 1) | ((_a & 2) << 1) | ((_a & 4) << 2) | ((_a & 8) << 3))
        _sb = ((_b & 1) | ((_b & 2) << 1) | ((_b & 4) << 2) | ((_b & 8) << 3))
        _INTERLEAVE4[(_a << 4) | _b] = _sa | (_sb << 1)

_WIDE8 = [0] * 256
for _v in range(256):
    _acc = 0
    for _k in range(8):
        _acc |= ((_v >> _k) & 1) << (2 * _k)
    _WIDE8[_v] = _acc

_NIBBLES_EVEN: List[Tuple[int, int]] = []
_NIBBLES_ODD: List[Tuple[int, int]] = []
for _b in range(256):
    _ev = ((_b & 1) | ((_b >> 1) & 2) | ((_b >> 2) & 4) | ((_b >> 3) & 8))
    _od = (((_b >> 1) & 1) | ((_b >> 2) & 2) | ((_b >> 3) & 4) | ((_b >> 4) & 8))
    _zev = (_ev >> 1) ^ (-(_ev & 1))
    _zod = (_od >> 1) ^ (-(_od & 1))
    _NIBBLES_EVEN.append((_zev, _zod))
    _NIBBLES_ODD.append((_zod, _zev))

_BC1_CODE = (0, 2, 3, 1)
_BC4_CODE = (0, 2, 3, 4, 5, 6, 7, 1)

_ANCHOR2 = (
    15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15,
    15,  2,  8,  2,  2,  8,  8, 15,  2,  8,  2,  2,  8,  8,  2,  2,
    15, 15,  6,  8,  2,  8, 15, 15,  2,  8,  2,  2,  2, 15, 15,  6,
     6,  2,  6,  8, 15, 15,  2,  2, 15, 15, 15, 15, 15,  2,  2, 15,
)
_ANCHOR3A = (
     3,  3, 15, 15,  8,  3, 15, 15,  8,  8,  6,  6,  6,  5,  3,  3,
     3,  3,  8, 15,  3,  3,  6, 10,  5,  8,  8,  6,  8,  5, 15, 15,
     8, 15,  3,  5,  6, 10,  8, 15, 15,  3, 15,  5, 15, 15, 15, 15,
     3, 15,  5,  5,  5,  8,  5, 10,  5, 10,  8, 13, 15, 12,  3,  3,
)
_ANCHOR3B = (
    15,  8,  8,  3, 15, 15,  3,  8, 15, 15, 15, 15, 15, 15, 15,  8,
    15,  8, 15,  3, 15,  8, 15,  8,  3, 15,  6, 10, 15, 15, 10,  8,
    15,  3, 15, 10, 10,  8,  9, 10,  6, 15,  8, 15,  3,  6,  6,  8,
    15,  3, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15,  3, 15, 15,  8,
)

_BC7_BITS = (
    (4, 4, 4, 0),
    (6, 6, 6, 0),
    (5, 5, 5, 0),
    (7, 7, 7, 0),
    (5, 5, 5, 6),
    (7, 7, 7, 8),
    (7, 7, 7, 7),
    (5, 5, 5, 5),
)
_BC7_INDEX = ((3, 0), (3, 0), (2, 0), (2, 0), (3, 2), (2, 2), (4, 0), (2, 0))
_BC7_PBITS = (True, True, False, True, False, False, True, True)

_BC6_BITS = (
    (0, 0, 0, 0),
    (10, 5, 5, 5),
    (7, 6, 6, 6),
    (11, 5, 4, 4),
    (11, 4, 5, 4),
    (11, 4, 4, 5),
    (9, 5, 5, 5),
    (8, 6, 5, 5),
    (8, 5, 6, 5),
    (8, 5, 5, 6),
    (6, 6, 6, 6),
    (10, 10, 10, 10),
    (11, 9, 9, 9),
    (12, 8, 8, 8),
    (16, 4, 4, 4),
)
_BC6_CODE = (
    (0, 0), (0, 2), (1, 2), (2, 5), (6, 5), (10, 5), (14, 5),
    (18, 5), (22, 5), (26, 5), (30, 5), (3, 5), (7, 5), (11, 5), (15, 5),
)
_R, _G, _B = 0, 1, 2
_D = (3, 0, 0, 5)
_BC6_LAYOUT = (
    (),
    ((_G,2,4,1),(_B,2,4,1),(_B,3,4,1),(_R,0,0,10),(_G,0,0,10),(_B,0,0,10),(_R,1,0,5),(_G,3,4,1),(_G,2,0,4),(_G,1,0,5),(_B,3,0,1),(_G,3,0,4),(_B,1,0,5),(_B,3,1,1),(_B,2,0,4),(_R,2,0,5),(_B,3,2,1),(_R,3,0,5),(_B,3,3,1),_D),
    ((_G,2,5,1),(_G,3,4,1),(_G,3,5,1),(_R,0,0,7),(_B,3,0,1),(_B,3,1,1),(_B,2,4,1),(_G,0,0,7),(_B,2,5,1),(_B,3,2,1),(_G,2,4,1),(_B,0,0,7),(_B,3,3,1),(_B,3,5,1),(_B,3,4,1),(_R,1,0,6),(_G,2,0,4),(_G,1,0,6),(_G,3,0,4),(_B,1,0,6),(_B,2,0,4),(_R,2,0,6),(_R,3,0,6),_D),
    ((_R,0,0,10),(_G,0,0,10),(_B,0,0,10),(_R,1,0,5),(_R,0,10,1),(_G,2,0,4),(_G,1,0,4),(_G,0,10,1),(_B,3,0,1),(_G,3,0,4),(_B,1,0,4),(_B,0,10,1),(_B,3,1,1),(_B,2,0,4),(_R,2,0,5),(_B,3,2,1),(_R,3,0,5),(_B,3,3,1),_D),
    ((_R,0,0,10),(_G,0,0,10),(_B,0,0,10),(_R,1,0,4),(_R,0,10,1),(_G,3,4,1),(_G,2,0,4),(_G,1,0,5),(_G,0,10,1),(_G,3,0,4),(_B,1,0,4),(_B,0,10,1),(_B,3,1,1),(_B,2,0,4),(_R,2,0,4),(_B,3,0,1),(_B,3,2,1),(_R,3,0,4),(_G,2,4,1),(_B,3,3,1),_D),
    ((_R,0,0,10),(_G,0,0,10),(_B,0,0,10),(_R,1,0,4),(_R,0,10,1),(_B,2,4,1),(_G,2,0,4),(_G,1,0,4),(_G,0,10,1),(_B,3,0,1),(_G,3,0,4),(_B,1,0,5),(_B,0,10,1),(_B,2,0,4),(_R,2,0,4),(_B,3,1,1),(_B,3,2,1),(_R,3,0,4),(_B,3,4,1),(_B,3,3,1),_D),
    ((_R,0,0,9),(_B,2,4,1),(_G,0,0,9),(_G,2,4,1),(_B,0,0,9),(_B,3,4,1),(_R,1,0,5),(_G,3,4,1),(_G,2,0,4),(_G,1,0,5),(_B,3,0,1),(_G,3,0,4),(_B,1,0,5),(_B,3,1,1),(_B,2,0,4),(_R,2,0,5),(_B,3,2,1),(_R,3,0,5),(_B,3,3,1),_D),
    ((_R,0,0,8),(_G,3,4,1),(_B,2,4,1),(_G,0,0,8),(_B,3,2,1),(_G,2,4,1),(_B,0,0,8),(_B,3,3,1),(_B,3,4,1),(_R,1,0,6),(_G,2,0,4),(_G,1,0,5),(_B,3,0,1),(_G,3,0,4),(_B,1,0,5),(_B,3,1,1),(_B,2,0,4),(_R,2,0,6),(_R,3,0,6),_D),
    ((_R,0,0,8),(_B,3,0,1),(_B,2,4,1),(_G,0,0,8),(_G,2,5,1),(_G,2,4,1),(_B,0,0,8),(_G,3,5,1),(_B,3,4,1),(_R,1,0,5),(_G,3,4,1),(_G,2,0,4),(_G,1,0,6),(_G,3,0,4),(_B,1,0,5),(_B,3,1,1),(_B,2,0,4),(_R,2,0,5),(_B,3,2,1),(_R,3,0,5),(_B,3,3,1),_D),
    ((_R,0,0,8),(_B,3,1,1),(_B,2,4,1),(_G,0,0,8),(_B,2,5,1),(_G,2,4,1),(_B,0,0,8),(_B,3,5,1),(_B,3,4,1),(_R,1,0,5),(_G,3,4,1),(_G,2,0,4),(_G,1,0,5),(_B,3,0,1),(_G,3,0,4),(_B,1,0,6),(_B,2,0,4),(_R,2,0,5),(_B,3,2,1),(_R,3,0,5),(_B,3,3,1),_D),
    ((_R,0,0,6),(_G,3,4,1),(_B,3,0,1),(_B,3,1,1),(_B,2,4,1),(_G,0,0,6),(_G,2,5,1),(_B,2,5,1),(_B,3,2,1),(_G,2,4,1),(_B,0,0,6),(_G,3,5,1),(_B,3,3,1),(_B,3,5,1),(_B,3,4,1),(_R,1,0,6),(_G,2,0,4),(_G,1,0,6),(_G,3,0,4),(_B,1,0,6),(_B,2,0,4),(_R,2,0,6),(_R,3,0,6),_D),
    ((_R,0,0,10),(_G,0,0,10),(_B,0,0,10),(_R,1,0,10),(_G,1,0,10),(_B,1,0,10)),
    ((_R,0,0,10),(_G,0,0,10),(_B,0,0,10),(_R,1,0,9),(_R,0,10,1),(_G,1,0,9),(_G,0,10,1),(_B,1,0,9),(_B,0,10,1)),
    ((_R,0,0,10),(_G,0,0,10),(_B,0,0,10),(_R,1,0,8),(_R,0,10,2),(_G,1,0,8),(_G,0,10,2),(_B,1,0,8),(_B,0,10,2)),
    ((_R,0,0,10),(_G,0,0,10),(_B,0,0,10),(_R,1,0,4),(_R,0,10,6),(_G,1,0,4),(_G,0,10,6),(_B,1,0,4),(_B,0,10,6)),
)


class BcpackTables:
    """Parsed BCPack static model, rank, control, and dictionary tables."""

    def __init__(self, data: bytes) -> None:
        if len(data) != TABLES_SIZE:
            raise BcpackError(f"table file has wrong size: {len(data)} != {TABLES_SIZE}")
        off = 0
        self.freq: List[List[int]] = []
        self.start: List[List[int]] = []
        self.bucket: List[List[int]] = []
        self.recip: List[List[int]] = []
        for m in range(MODELS):
            fm = list(struct.unpack_from("<9H", data, off))
            off += 18
            used = m // 16 + 2
            sm = [65536] * (BUCKETS + 1)
            rm = [0] * BUCKETS
            at = 0
            for b in range(used):
                if fm[b] == 0:
                    raise BcpackError(f"model {m} bucket {b} empty")
                sm[b] = at
                rm[b] = ((1 << 32) + fm[b] - 1) // fm[b]
                at += fm[b] << (b - 1 if b > 0 else 0)
            if at != 65536:
                raise BcpackError(f"model {m} sum {at} != 65536")
            bm = [0] * 256
            for w in range(256):
                first = w << 8
                c = 0
                for b in range(1, BUCKETS + 1):
                    if sm[b] <= first:
                        c += 1
                    else:
                        break
                bm[w] = c
            self.freq.append(fm)
            self.start.append(sm)
            self.bucket.append(bm)
            self.recip.append(rm)

        self.rank1 = data[off : off + 256]; off += 256
        self.rank3a = data[off : off + 64]; off += 64
        self.rank3c = data[off : off + 256]; off += 256
        self.rank4 = data[off : off + 64]; off += 64
        self.rank5 = data[off : off + 64]; off += 64
        self.ctrl7 = struct.unpack_from("<512H", data, off); off += 1024

        def read_plain(ep_n: int, ix_n: int) -> List[Tuple[Tuple[int, ...], Tuple[int, ...]]]:
            nonlocal off
            out = []
            for _ in range(DICTIONARY):
                ep = tuple(data[off : off + ep_n]) + (0,) * (8 - ep_n)
                off += ep_n
                ix = tuple(data[off : off + ix_n]) + (0,) * (32 - ix_n)
                off += ix_n
                out.append((ep, ix))
            return out

        self.bc1 = read_plain(6, 16)
        self.bc3 = read_plain(8, 32)
        self.bc4 = read_plain(2, 16)
        self.bc5 = read_plain(4, 32)

        self.bc6 = []
        for _ in range(DICTIONARY):
            off += 1  # endpoint mode byte unused
            e_flat = struct.unpack_from("<12H", data, off); off += 24
            ep6 = (e_flat[0:3], e_flat[3:6], e_flat[6:9], e_flat[9:12])
            imode = data[off]; off += 1
            ix6 = struct.unpack_from("<16h", data, off); off += 32
            self.bc6.append((ep6, (imode, ix6)))

        self.bc7 = []
        for _ in range(DICTIONARY):
            ctrl = struct.unpack_from("<H", data, off)[0]; off += 2
            r_flat = struct.unpack_from("<24H", data, off); off += 48
            rows = (r_flat[0:8], r_flat[8:16], r_flat[16:24])
            b0, b1 = data[off], data[off + 1]; off += 2
            ix_flat = struct.unpack_from("<32h", data, off); off += 64
            self.bc7.append(((ctrl, rows), ((b0, b1), (ix_flat[0:16], ix_flat[16:32]))))


_BUILTIN_TABLES: Optional[BcpackTables] = None


def builtin_tables() -> BcpackTables:
    global _BUILTIN_TABLES
    if _BUILTIN_TABLES is None:
        with open(DEFAULT_TABLES_PATH, "rb") as f:
            _BUILTIN_TABLES = BcpackTables(f.read())
    return _BUILTIN_TABLES


def _decode_lanes(t: BcpackTables, widths: Tuple[int, ...], per: int, blocks: int, src: bytes) -> bytearray:
    nlanes = len(widths)
    stride = nlanes * per
    total_pos = blocks * per
    records = bytearray(blocks * stride)

    # Parallel arrays for lane state (faster than object attribute lookup in CPython)
    l_width = list(widths)
    l_phase = [0] * nlanes
    l_long = [False] * nlanes
    l_reset = [False] * nlanes
    l_model = [0] * nlanes
    l_need = [True] * nlanes
    l_latch = [-1] * nlanes
    l_out = [-1] * nlanes
    l_stalled = [False] * nlanes
    l_x = [0] * nlanes
    l_left = [0] * nlanes

    freq_all = t.freq
    start_all = t.start
    bucket_all = t.bucket
    recip_all = t.recip

    full = (1 << nlanes) - 1
    pos = 0
    done = 0
    idle = 0
    at = 0
    src_pos = 0
    src_len = len(src)

    while pos < total_pos:
        taken = 0
        moved = False
        for j in range(nlanes):
            bit = 1 << j
            before = taken
            if not l_stalled[j]:
                ph = l_phase[j]
                if ph != 3:
                    b = l_latch[j]
                    if b >= 0:
                        l_latch[j] = -1
                        l_need[j] = True
                        if ph == 0:
                            group = l_width[j] - (b >> 6)
                            l_model[j] = group * 16 + (b & 15)
                            l_reset[j] = (b & 0x10) != 0
                            l_long[j] = (b & 0x20) != 0
                            l_left[j] = 0
                            l_phase[j] = 1
                        elif ph == 1:
                            if l_long[j]:
                                l_left[j] = b
                                l_phase[j] = 2
                            else:
                                l_left[j] = b + 1
                                l_phase[j] = 3
                        else:
                            l_left[j] = ((b << 8) | l_left[j]) + 257
                            l_phase[j] = 3
                else:
                    x = l_x[j]
                    if x < LOW and l_latch[j] >= 0:
                        b = l_latch[j]
                        l_latch[j] = -1
                        l_left[j] = (l_left[j] - 1) & 0xFFFFFFFF
                        x = ((x << 8) | b) & 0xFFFFFFFF
                    l_need[j] = l_left[j] != 0 and l_latch[j] < 0
                    if x > LOW:
                        m = l_model[j]
                        fm = freq_all[m]
                        sm = start_all[m]
                        slot = x & 0xFFFF
                        bk = bucket_all[m][slot >> 8]
                        while sm[bk + 1] <= slot:
                            bk += 1
                        if bk == 0:
                            sym = 0
                            f = fm[0] - 1
                            rem = (slot - 1) & 0xFFFFFFFF
                        else:
                            offset = slot - sm[bk]
                            q = (offset * recip_all[m][bk]) >> 32
                            sym = (1 << (bk - 1)) + q
                            f = fm[bk]
                            rem = offset - q * f
                        l_x[j] = (((x >> 16) * f) + rem) & 0xFFFFFFFF
                        l_out[j] = sym & 0xFF
                    elif l_left[j] != 0:
                        l_x[j] = x
                    else:
                        l_phase[j] = 0
                        l_need[j] = l_latch[j] < 0
                        if l_reset[j]:
                            l_x[j] = 0

            waiting = l_out[j] >= 0 and (done & bit) != 0
            if l_need[j] and not waiting and taken < ROUND_BYTES:
                if src_pos < src_len:
                    l_latch[j] = src[src_pos]
                    src_pos += 1
                    taken += 1
            stalled = (l_need[j] and before >= ROUND_BYTES) or waiting
            l_stalled[j] = stalled
            if not stalled and l_out[j] >= 0:
                records[at + j * per] = l_out[j]
                l_out[j] = -1
                done |= bit
                moved = True

        if done == full:
            pos += 1
            if pos % per == 0:
                at += stride - per + 1
            else:
                at += 1
            done = 0
            moved = True

        idle = 0 if (taken > 0 or moved) else idle + 1
        if idle > 3:
            raise BcpackError("stream ends early or is corrupt")

    return records


def _references(rec: memoryview, off: int, paired: bool) -> Tuple[int, int]:
    if paired:
        d = _INTERLEAVE4[(rec[off] << 4) | rec[off + 1]]
        ix = _INTERLEAVE4[(rec[off + 2] << 4) | rec[off + 3]]
    else:
        d = rec[off]
        ix = rec[off + 1]
    delta = (d >> 1) ^ (-(d & 1) & 0xFF)
    return (ix + delta) & 0xFF, ix


def _zz(v: int, bits: int) -> int:
    mask = (1 << bits) - 1
    return ((v >> 1) ^ (mask if (v & 1) else 0)) & mask


def _add_index(cur: int, bits: int, refv: int, ref_bits: int) -> int:
    if bits == 0:
        return 0
    u_cur = ((cur & 0xFFFF) << (16 - bits)) & 0xFFFF
    u_ref = 0 if (ref_bits == 0 or ref_bits > 16) else (((refv & 0xFFFF) << (16 - ref_bits)) & 0xFFFF)
    s = (u_cur + u_ref) & 0xFFFF
    if s >= 0x8000:
        s -= 0x10000
    return s >> (16 - bits)


def _decode_plain(
    bc: int,
    records: bytearray,
    stride: int,
    blocks: int,
    t: BcpackTables,
) -> bytearray:
    if bc == 1:
        ep_w = (5, 6, 5, 5, 6, 5)
        ix_w = (2,) * 16
        paired = False
        dictionary = t.bc1
        blk_sz = 8
    elif bc == 3:
        ep_w = (5, 6, 5, 5, 6, 5, 8, 8)
        ix_w = (3,) * 16 + (2,) * 16
        paired = True
        dictionary = t.bc3
        blk_sz = 16
    elif bc == 4:
        ep_w = (8, 8)
        ix_w = (3,) * 16
        paired = False
        dictionary = t.bc4
        blk_sz = 8
    else:  # bc == 5
        ep_w = (8, 8, 8, 8)
        ix_w = (3,) * 32
        paired = True
        dictionary = t.bc5
        blk_sz = 16

    ep_masks = tuple((1 << b) - 1 for b in ep_w)
    ix_masks = tuple((1 << b) - 1 for b in ix_w)
    n_ep = len(ep_w)
    n_ix = len(ix_w)

    zero_ep = (0,) * 8
    zero_ix = (0,) * 32
    history_ep = [zero_ep] * HISTORY
    history_ix = [zero_ix] * HISTORY
    out = bytearray(blocks * blk_sz)
    mv = memoryview(records)

    r1, r3a, r3c, r4, r5 = t.rank1, t.rank3a, t.rank3c, t.rank4, t.rank5

    for i in range(blocks):
        ro = i * stride
        ep_ref_i, ix_ref_i = _references(mv, ro, paired)
        if ep_ref_i == 0:
            ref_ep = zero_ep
        elif ep_ref_i <= i:
            ref_ep = history_ep[(i - ep_ref_i) & 0xFF]
        else:
            ref_ep = dictionary[ep_ref_i - i - 1][0]

        if ix_ref_i == 0:
            ref_ix = zero_ix
        elif ix_ref_i <= i:
            ref_ix = history_ix[(i - ix_ref_i) & 0xFF]
        else:
            ref_ix = dictionary[ix_ref_i - i - 1][1]

        if bc == 1:
            ep = [
                (_zz(records[ro + 2], 5) + ref_ep[0]) & 31,
                (_zz(records[ro + 3], 6) + ref_ep[1]) & 63,
                (_zz(records[ro + 4], 5) + ref_ep[2]) & 31,
                (_zz(records[ro + 5], 5) + ref_ep[3]) & 31,
                (_zz(records[ro + 6], 6) + ref_ep[4]) & 63,
                (_zz(records[ro + 7], 5) + ref_ep[5]) & 31,
            ]
            ix = [0] * 16
            for q in range(4):
                v = r1[records[ro + 8 + q]]
                base = (q >> 1) * 8 + (q & 1) * 2
                ix[base] = ((v & 3) + ref_ix[base]) & 3
                ix[base + 1] = (((v >> 2) & 3) + ref_ix[base + 1]) & 3
                ix[base + 4] = (((v >> 4) & 3) + ref_ix[base + 4]) & 3
                ix[base + 5] = (((v >> 6) & 3) + ref_ix[base + 5]) & 3
            history_ep[i & 0xFF] = tuple(ep)
            history_ix[i & 0xFF] = tuple(ix)
            c0 = (ep[0] << 11) | (ep[1] << 5) | ep[2]
            c1 = (ep[3] << 11) | (ep[4] << 5) | ep[5]
            bits = 0
            for p in range(16):
                bits |= _BC1_CODE[ix[p]] << (2 * p)
            struct.pack_into("<HHI", out, i * 8, c0, c1, bits)

        elif bc == 4:
            ep = [
                (_zz(records[ro + 2], 8) + ref_ep[0]) & 255,
                (_zz(records[ro + 3], 8) + ref_ep[1]) & 255,
            ]
            ix = [0] * 16
            for k in range(8):
                v = r4[records[ro + 4 + k] & 63]
                ix[2 * k] = ((v & 7) + ref_ix[2 * k]) & 7
                ix[2 * k + 1] = (((v >> 4) & 7) + ref_ix[2 * k + 1]) & 7
            history_ep[i & 0xFF] = tuple(ep)
            history_ix[i & 0xFF] = tuple(ix)
            val = (ep[0] ^ 0x80) | ((ep[1] ^ 0x80) << 8)
            for p in range(16):
                val |= _BC4_CODE[ix[p]] << (16 + 3 * p)
            struct.pack_into("<Q", out, i * 8, val)

        elif bc == 5:
            ep = [(_zz(records[ro + 4 + k], 8) + ref_ep[k]) & 255 for k in range(4)]
            ix = [0] * 32
            for k in range(16):
                v = r5[records[ro + 8 + k] & 63]
                ix[2 * k] = ((v & 7) + ref_ix[2 * k]) & 7
                ix[2 * k + 1] = (((v >> 4) & 7) + ref_ix[2 * k + 1]) & 7
            history_ep[i & 0xFF] = tuple(ep)
            history_ix[i & 0xFF] = tuple(ix)
            v0 = (ep[0] ^ 0x80) | ((ep[1] ^ 0x80) << 8)
            v1 = (ep[2] ^ 0x80) | ((ep[3] ^ 0x80) << 8)
            for p in range(16):
                v0 |= _BC4_CODE[ix[p]] << (16 + 3 * p)
                v1 |= _BC4_CODE[ix[16 + p]] << (16 + 3 * p)
            struct.pack_into("<QQ", out, i * 16, v0, v1)

        else:  # bc == 3
            ep = [
                (_zz(records[ro + 14], 5) + ref_ep[0]) & 31,
                (_zz(records[ro + 16], 6) + ref_ep[1]) & 63,
                (_zz(records[ro + 18], 5) + ref_ep[2]) & 31,
                (_zz(records[ro + 15], 5) + ref_ep[3]) & 31,
                (_zz(records[ro + 17], 6) + ref_ep[4]) & 63,
                (_zz(records[ro + 19], 5) + ref_ep[5]) & 31,
                (_zz(records[ro + 4], 8) + ref_ep[6]) & 255,
                (_zz(records[ro + 5], 8) + ref_ep[7]) & 255,
            ]
            ix = [0] * 32
            for k in range(8):
                v = r3a[records[ro + 6 + k] & 63]
                ix[2 * k] = ((v & 7) + ref_ix[2 * k]) & 7
                ix[2 * k + 1] = (((v >> 4) & 7) + ref_ix[2 * k + 1]) & 7
            for q in range(4):
                v = r3c[records[ro + 20 + q]]
                base = 16 + (q >> 1) * 8 + (q & 1) * 2
                ix[base] = ((v & 3) + ref_ix[base]) & 3
                ix[base + 1] = (((v >> 2) & 3) + ref_ix[base + 1]) & 3
                ix[base + 4] = (((v >> 4) & 3) + ref_ix[base + 4]) & 3
                ix[base + 5] = (((v >> 6) & 3) + ref_ix[base + 5]) & 3
            history_ep[i & 0xFF] = tuple(ep)
            history_ix[i & 0xFF] = tuple(ix)
            va = (ep[6] ^ 0x80) | ((ep[7] ^ 0x80) << 8)
            for p in range(16):
                va |= _BC4_CODE[ix[p]] << (16 + 3 * p)
            c0 = (ep[0] << 11) | (ep[1] << 5) | ep[2]
            c1 = (ep[3] << 11) | (ep[4] << 5) | ep[5]
            cbits = 0
            for p in range(16):
                cbits |= _BC1_CODE[ix[16 + p]] << (2 * p)
            struct.pack_into("<QHHI", out, i * 16, va, c0, c1, cbits)

    return out


def _decode_bc7(records: bytearray, blocks: int, t: BcpackTables) -> bytearray:
    zero_ep = (0, ((0,) * 8, (0,) * 8, (0,) * 8))
    zero_ix = ((0, 0), ((0,) * 16, (0,) * 16))
    hist_ep = [zero_ep] * HISTORY
    hist_ix = [zero_ix] * HISTORY
    out = bytearray(blocks * 16)
    mv = memoryview(records)
    ctrl7 = t.ctrl7
    dict7 = t.bc7

    for i in range(blocks):
        ro = i * 32
        ep_ref_i, ix_ref_i = _references(mv, ro, True)
        ctrl = ctrl7[((records[ro + 31] & 15) << 5) | (records[ro + 30] & 31)]
        if ctrl == 0:
            raise BcpackError("unused BC7 control code")
        mode = ctrl & 7
        subsets = (ctrl & 0xFF) >> 6
        rot = (ctrl >> 3) & 3
        prec = list(_BC7_BITS[mode])
        if rot != 0:
            prec[3], prec[rot - 1] = prec[rot - 1], prec[3]
        elif _BC7_PBITS[mode]:
            prec[0] += 1

        three = subsets == 3
        s = records
        stored = (
            (s[ro+4], s[ro+5], s[ro+6], s[ro+7], s[ro+8], s[ro+9], 0 if three else s[ro+10], 0 if three else s[ro+11]),
            (s[ro+12], s[ro+13], s[ro+14], s[ro+15], s[ro+16], s[ro+17], 0 if three else s[ro+18], 0 if three else s[ro+19]),
            (s[ro+20], s[ro+21], s[ro+10] if three else 0, s[ro+11] if three else 0, s[ro+18] if three else 0, s[ro+19] if three else 0, 0, 0),
        )
        if ep_ref_i == 0:
            r_ctrl, r_rows = zero_ep
        elif ep_ref_i <= i:
            r_ctrl, r_rows = hist_ep[(i - ep_ref_i) & 0xFF]
        else:
            r_ctrl, r_rows = dict7[ep_ref_i - i - 1][0]

        common = min(subsets, (r_ctrl & 0xFF) >> 6)
        columns = 8 if prec[3] > 0 else 6
        rows = [[0] * 8, [0] * 8, [0] * 8]
        for c in range(columns):
            p = prec[c >> 1]
            if p == 0:
                continue
            sh = 16 - p
            mask = (0xFFFF << sh) & 0xFFFF
            for row in range(subsets):
                v = stored[row][c]
                res = (((v >> 1) ^ (0xFFFF if (v & 1) else 0)) << sh) & 0xFFFF
                base = r_rows[row if row < common else 0][c] & mask
                rows[row][c] = (base + res) & 0xFFFF

        bits = _BC7_INDEX[mode]
        if ix_ref_i == 0:
            rx_bits, rx_ix = zero_ix
        elif ix_ref_i <= i:
            rx_bits, rx_ix = hist_ix[(i - ix_ref_i) & 0xFF]
        else:
            rx_bits, rx_ix = dict7[ix_ref_i - i - 1][1]

        ix_sets = [[0] * 16, [0] * 16]
        for s_idx, offsets in enumerate(((22, 24, 26, 28), (12, 14, 16, 20))):
            b_cur = bits[s_idx]
            if b_cur == 0:
                continue
            b_ref = rx_bits[s_idx]
            r_arr = rx_ix[s_idx]
            dst_arr = ix_sets[s_idx]
            for k, o in enumerate(offsets):
                nib_tbl = _NIBBLES_ODD if k < 3 else _NIBBLES_EVEN
                p_base = 4 * k
                v0, v1 = nib_tbl[s[ro + o]]
                v2, v3 = nib_tbl[s[ro + o + 1]]
                dst_arr[p_base] = _add_index(v0, b_cur, r_arr[p_base], b_ref)
                dst_arr[p_base + 1] = _add_index(v1, b_cur, r_arr[p_base + 1], b_ref)
                dst_arr[p_base + 2] = _add_index(v2, b_cur, r_arr[p_base + 2], b_ref)
                dst_arr[p_base + 3] = _add_index(v3, b_cur, r_arr[p_base + 3], b_ref)

        ep_tuple = (ctrl, (tuple(rows[0]), tuple(rows[1]), tuple(rows[2])))
        ix_tuple = (bits, (tuple(ix_sets[0]), tuple(ix_sets[1])))
        hist_ep[i & 0xFF] = ep_tuple
        hist_ix[i & 0xFF] = ix_tuple

        # Pack 128-bit BC7 block
        part = (ctrl >> 8) & 63
        wv = 1 << mode
        at = mode + 1
        if mode == 0:
            wv |= part << at; at += 4
        elif mode in (1, 2, 3, 7):
            wv |= part << at; at += 6
        elif mode == 4:
            wv |= rot << at; at += 2
            wv |= ((ctrl >> 5) & 1) << at; at += 1
        elif mode == 5:
            wv |= rot << at; at += 2

        ends = 2 * subsets
        order = [0, 1, 2, 3]
        if rot != 0:
            order[3], order[rot - 1] = order[rot - 1], order[3]
        has_pb = _BC7_PBITS[mode]
        for ch in order:
            p = prec[ch]
            if p == 0:
                continue
            drop = 1 if (ch == 0 and has_pb) else 0
            n = p - drop
            mask_n = (1 << n) - 1
            sh = 16 - p + drop
            for e in range(ends):
                val = (rows[e >> 1][2 * ch + (e & 1)] >> sh) & mask_n
                wv |= val << at
                at += n

        if mode == 1:
            sh0 = 16 - prec[0]
            for row in range(subsets):
                wv |= ((rows[row][0] >> sh0) & 1) << at; at += 1
        elif has_pb:
            sh0 = 16 - prec[0]
            for e in range(ends):
                wv |= ((rows[e >> 1][e & 1] >> sh0) & 1) << at; at += 1

        if subsets == 2:
            anchors = (0, _ANCHOR2[part])
        elif subsets == 3:
            anchors = (0, _ANCHOR3A[part], _ANCHOR3B[part])
        else:
            anchors = (0,)

        set_order = (1, 0) if mode == 4 else ((0, 1) if mode == 5 else (0,))
        for si_set in set_order:
            b_cur = bits[si_set]
            arr = ix_sets[si_set]
            for p_idx in range(16):
                n = b_cur - (1 if p_idx in anchors else 0)
                wv |= (arr[p_idx] & ((1 << n) - 1)) << at
                at += n

        out[i * 16 : i * 16 + 16] = wv.to_bytes(16, "little")

    return out


def _decode_bc6(records: bytearray, blocks: int, t: BcpackTables) -> bytearray:
    zero_ep = ((0, 0, 0),) * 4
    zero_ix = (11, (0,) * 16)
    hist_ep = [zero_ep] * HISTORY
    hist_ix = [zero_ix] * HISTORY
    out = bytearray(blocks * 16)
    mv = memoryview(records)
    dict6 = t.bc6

    def z16(v: int) -> int:
        return ((v >> 1) ^ (0xFFFF if (v & 1) else 0)) & 0xFFFF

    def ibits(m: int) -> int:
        if 1 <= m <= 10:
            return 3
        return 4 if 11 <= m <= 14 else 0

    for i in range(blocks):
        ro = i * 32
        ep_ref_i, ix_ref_i = _references(mv, ro, True)
        mode = (records[ro + 30] + 1) & 0xFF
        if not (1 <= mode <= 14):
            raise BcpackError(f"BC6H mode out of range: {mode}")
        two = mode < 11
        sh = tuple(16 - b for b in _BC6_BITS[mode])
        e0 = (
            z16(_WIDE8[records[ro + 4]] | (_WIDE8[records[ro + 5]] << 1)),
            z16(_WIDE8[records[ro + 6]] | (_WIDE8[records[ro + 7]] << 1)),
            z16(_WIDE8[records[ro + 8]] | (_WIDE8[records[ro + 9]] << 1)),
        )
        e1 = (
            z16(_WIDE8[records[ro + 10]] | (_WIDE8[records[ro + 11]] << 1)),
            z16(_WIDE8[records[ro + 12]] | (_WIDE8[records[ro + 13]] << 1)),
            z16(_WIDE8[records[ro + 14]] | (_WIDE8[records[ro + 15]] << 1)),
        )
        if two:
            e2 = (z16(records[ro + 16]), z16(records[ro + 18]), z16(records[ro + 20]))
            e3 = (z16(records[ro + 17]), z16(records[ro + 19]), z16(records[ro + 21]))
        else:
            e2, e3 = e0, e1

        if ep_ref_i == 0:
            r_ep = zero_ep
        elif ep_ref_i <= i:
            r_ep = hist_ep[(i - ep_ref_i) & 0xFF]
        else:
            r_ep = dict6[ep_ref_i - i - 1][0]

        m0 = (0xFFFF << sh[0]) & 0xFFFF
        ep = [
            [(r_ep[0][c] + ((e0[c] << sh[0]) & 0xFFFF)) & m0 for c in range(3)],
            [0, 0, 0],
            [0, 0, 0],
            [0, 0, 0],
        ]
        for k, res in enumerate((e1, e2, e3)[: (3 if two else 1)]):
            for c in range(3):
                mc = (0xFFFF << sh[1 + c]) & 0xFFFF
                ep[k + 1][c] = (r_ep[k + 1][c] + ((res[c] << sh[1 + c]) & 0xFFFF)) & mc
        if not two:
            for c in range(3):
                ep[2][c] = ((ep[0][c] >> sh[0]) << sh[1]) & 0xFFFF
            ep[3] = list(ep[1])

        if ix_ref_i == 0:
            rx_mode, rx_ix = zero_ix
        elif ix_ref_i <= i:
            rx_mode, rx_ix = hist_ix[(i - ix_ref_i) & 0xFF]
        else:
            rx_mode, rx_ix = dict6[ix_ref_i - i - 1][1]

        b_cur = ibits(mode)
        b_ref = ibits(rx_mode)
        ix = [0] * 16
        for k in range(8):
            nib_tbl = _NIBBLES_ODD if k < 6 else _NIBBLES_EVEN
            v0, v1 = nib_tbl[records[ro + 22 + k]]
            ix[2 * k] = _add_index(v0, b_cur, rx_ix[2 * k], b_ref)
            ix[2 * k + 1] = _add_index(v1, b_cur, rx_ix[2 * k + 1], b_ref)

        hist_ep[i & 0xFF] = tuple(tuple(row) for row in ep)
        hist_ix[i & 0xFF] = (mode, tuple(ix))

        code, n = _BC6_CODE[mode]
        wv = code
        at = n
        part = records[ro + 31] & 31
        for ch, ep_i, first, length in _BC6_LAYOUT[mode]:
            if ch == 3:
                wv |= part << at; at += 5
            else:
                sh_v = sh[0] if ep_i == 0 else sh[1 + ch]
                fv = (ep[ep_i][ch] ^ 0x8000) >> sh_v
                wv |= ((fv >> first) & ((1 << length) - 1)) << at
                at += length

        anchor = _ANCHOR2[part] if two else 0
        bias = 1 << (b_cur - 1)
        for p in range(16):
            short = 1 if (p == 0 or p == anchor) else 0
            n_b = b_cur - short
            v = (ix[p] + bias) & ((1 << n_b) - 1)
            wv |= v << at
            at += n_b

        out[i * 16 : i * 16 + 16] = wv.to_bytes(16, "little")

    return out


_LAYOUTS = {
    1: ((7, 7, 4, 5, 4, 4, 5, 4, 7, 7, 7, 7), 1, 8),
    3: ((3, 3, 7, 5, 5, 5, 5, 4, 5, 4, 7, 7), 2, 16),
    4: ((7, 7, 7, 7, 5, 5, 5, 5, 5, 5, 5, 5), 1, 8),
    5: ((3, 3, 7, 7, 5, 5, 5, 5, 5, 5, 5, 5), 2, 16),
    6: ((3, 3, 7, 7, 7, 4, 4, 4, 5, 5, 5, 7, 7, 7, 7, 4), 2, 16),
    7: ((3, 3, 7, 7, 7, 7, 7, 6, 6, 4, 5, 7, 7, 7, 7, 4), 2, 16),
}


def decode_bcpack(bc: int, src: bytes, dst_len: int, tables: Optional[BcpackTables] = None) -> bytes:
    """Decompress a BCPack stream (`bc` in {1, 3, 4, 5, 6, 7}) into `dst_len` raw BCn bytes."""
    if bc not in _LAYOUTS:
        raise BcpackError(f"unsupported BCPack format BC{bc}")
    widths, per, block_sz = _LAYOUTS[bc]
    if dst_len <= 0 or dst_len % block_sz != 0:
        raise BcpackError(f"dst_len {dst_len} is not a multiple of {block_sz}")
    t = tables or builtin_tables()
    blocks = dst_len // block_sz
    records = _decode_lanes(t, widths, per, blocks, src)
    if bc in (1, 3, 4, 5):
        return bytes(_decode_plain(bc, records, len(widths) * per, blocks, t))
    if bc == 6:
        return bytes(_decode_bc6(records, blocks, t))
    return bytes(_decode_bc7(records, blocks, t))
