"""RPF9 header, RDS5/ETPF texture database index, and resource chunk loaders."""

from __future__ import annotations

import bisect
import glob
import os
import struct
import zlib
from dataclasses import dataclass
from typing import BinaryIO, Dict, List, Optional, Tuple

RPF9_MAGIC = 0x52504639  # "RPF9"
RDS5_MAGIC = 0x35534452  # "RDS5"
ETPF_MAGIC = 0x46505445  # "ETPF"

VIRT_BASE = 0x50000000
PHYS_BASE = 0x60000000


@dataclass(frozen=True)
class Rpf9Header:
    magic: int
    header_section_end: int
    index_offset: int
    aux_size: int
    archive_id: int
    header_hash_count: int
    signature_block_size: int
    column_count: int
    base_column_index: int
    entry_count: int
    entries_checksum: int
    index_stride: int
    flags: int
    header_block: bytes


@dataclass(frozen=True)
class EtpfEntry:
    hash64: int
    ttpf_rel: str
    ttpf_path: str
    entry_index: int
    width: int
    height: int
    mip_count: int
    format_code: int
    w1: int
    w2: int
    w3: int

    @property
    def tile_mode(self) -> int:
        return (self.w1 >> 24) & 0xFF

    @property
    def start_vpage(self) -> int:
        return self.w2 & 0x1FFFFF


def read_rpf9_header(path: str) -> Rpf9Header:
    with open(path, "rb") as f:
        hdr = f.read(0x60)
    if len(hdr) < 0x60:
        raise ValueError(f"{path}: file too small for RPF9 header")
    magic = struct.unpack_from("<I", hdr, 0)[0]
    if magic != RPF9_MAGIC:
        raise ValueError(f"{path}: expected RPF9 magic, got 0x{magic:08X}")
    h_end, idx_off, aux_sz = struct.unpack_from("<3I", hdr, 0x04)
    arch_id = struct.unpack_from("<Q", hdr, 0x10)[0]
    _, hash_cnt = struct.unpack_from("<2H", hdr, 0x18)
    sig_sz = struct.unpack_from("<I", hdr, 0x1C)[0]
    col_cnt, base_col = struct.unpack_from("<2H", hdr, 0x20)
    ent_cnt, ent_crc = struct.unpack_from("<2I", hdr, 0x24)
    stride, flags = hdr[0x2C], hdr[0x2D]
    return Rpf9Header(
        magic=magic,
        header_section_end=h_end,
        index_offset=idx_off,
        aux_size=aux_sz,
        archive_id=arch_id,
        header_hash_count=hash_cnt,
        signature_block_size=sig_sz,
        column_count=col_cnt,
        base_column_index=base_col,
        entry_count=ent_cnt,
        entries_checksum=ent_crc,
        index_stride=stride,
        flags=flags,
        header_block=hdr[0x40:0x60],
    )


def _is_qb_start(dec: bytes) -> bool:
    if len(dec) < 0x80:
        return False
    minor_axis = struct.unpack_from("<I", dec, 0x6C)[0]
    v4 = struct.unpack_from("<f", dec, 0x7C)[0]
    return minor_axis <= 2 and abs(v4 - 4.0) < 0.01


def load_resource_chunks(
    rpf_path: str,
    offset: int,
    kind: str = "auto",
    max_chunks: int = 48,
) -> Tuple[bytes, bytes]:
    """Load sequential 16-byte-aligned zlib resource chunks into (d1_virtual, d2_physical).

    kind:
      - 'ped':   splits d1->d2 on 0x00004042 marker, skips 0xFFFFFFFF pad chunks in d1.
      - 'world': splits d1->d2 on QB header (u32[0x6C]<=2, f32[0x7C]==4.0), stops on next d1 header.
      - 'auto':  handles both seamlessly.
    """
    d1 = bytearray()
    d2 = bytearray()
    cur = offset
    in_d1 = True

    with open(rpf_path, "rb") as f:
        for ch in range(max_chunks):
            f.seek(cur)
            raw = f.read(4 * 1024 * 1024)
            if len(raw) < 2 or raw[0] != 0x78 or raw[1] not in (0x9C, 0xDA):
                break
            decomp = zlib.decompressobj()
            try:
                dec = decomp.decompress(raw)
            except zlib.error:
                break
            consumed = len(raw) - len(decomp.unused_data)
            if not dec or consumed <= 0:
                break

            if ch > 0:
                if kind in ("world", "auto") and len(dec) >= 16:
                    q0, q1 = struct.unpack_from("<QQ", dec, 0)
                    if q0 == 0 and VIRT_BASE <= q1 < VIRT_BASE + 0x01000000:
                        break
                if in_d1:
                    if kind in ("ped", "auto") and len(dec) >= 4 and dec[:4] == b"\x42\x40\x00\x00":
                        in_d1 = False
                    elif kind in ("world", "auto") and _is_qb_start(dec):
                        in_d1 = False

            if in_d1:
                if ch == 0 or kind == "world" or dec[:4] != b"\xff\xff\xff\xff":
                    d1.extend(dec)
            else:
                d2.extend(dec)

            cur = (cur + consumed + 15) & ~15

    return bytes(d1), bytes(d2)


class TtpfIndex:
    """In-memory index over all RDS5/ETPF .ttpf texture databases in a game folder."""

    def __init__(self, game_folder: str, filter_substr: Optional[str] = None) -> None:
        self.game_folder = game_folder
        self._tables: List[Tuple[str, str, int, int, Tuple[int, ...]]] = []
        self._load(filter_substr)

    def _load(self, filter_substr: Optional[str]) -> None:
        pattern = os.path.join(self.game_folder, "**", "*.ttpf")
        for tp in sorted(glob.glob(pattern, recursive=True)):
            rel = os.path.relpath(tp, self.game_folder)
            if filter_substr and filter_substr.lower() not in rel.lower():
                continue
            try:
                with open(tp, "rb") as f:
                    hdr = f.read(64)
                    if len(hdr) < 24 or struct.unpack_from("<I", hdr, 0)[0] != RDS5_MAGIC:
                        continue
                    c0_off = (struct.unpack_from("<I", hdr, 0x10)[0] & 0xFFFFFF) * 256
                    f.seek(c0_off)
                    et = f.read(16)
                    if len(et) < 16 or struct.unpack_from("<I", et, 0)[0] != ETPF_MAGIC:
                        continue
                    _, et_cnt, _ = struct.unpack_from("<3I", et, 4)
                    if et_cnt == 0:
                        continue
                    f.seek(c0_off + 16 + et_cnt * 16)
                    hb = f.read(et_cnt * 8)
                    if len(hb) < et_cnt * 8:
                        continue
                    hashes = struct.unpack_from(f"<{et_cnt}Q", hb)
                    self._tables.append((rel, tp, c0_off, et_cnt, hashes))
            except OSError:
                continue

    @property
    def file_count(self) -> int:
        return len(self._tables)

    def resolve(self, hash64: int) -> Optional[EtpfEntry]:
        for rel, tp, c0_off, cnt, hashes in self._tables:
            idx = bisect.bisect_left(hashes, hash64)
            if idx < cnt and hashes[idx] == hash64:
                with open(tp, "rb") as f:
                    f.seek(c0_off + 16 + idx * 16)
                    w0, w1, w2, w3 = struct.unpack_from("<4I", f.read(16))
                return EtpfEntry(
                    hash64=hash64,
                    ttpf_rel=rel,
                    ttpf_path=tp,
                    entry_index=idx,
                    width=(w0 & 0x3FFF) + 1,
                    height=((w0 >> 14) & 0x3FFF) + 1,
                    mip_count=(w0 >> 28) & 0xF,
                    format_code=w1 & 0xFFF,
                    w1=w1,
                    w2=w2,
                    w3=w3,
                )
        return None


def read_etpf_chunks(entry: EtpfEntry) -> List[Tuple[int, int, bytes]]:
    """Return list of (vpage, comp_mode, raw_bytes) chunks belonging to an ETPF texture entry.

    comp_mode = (cw0 >> 26) & 0xF:
      0 = raw/uncompressed, 1/3/4/5/6/7 = Xbox BCPack BCn, 8 = zlib.
    """
    chunks: List[Tuple[int, int, bytes]] = []
    with open(entry.ttpf_path, "rb") as f:
        f.seek(0, os.SEEK_END)
        file_size = f.tell()
        f.seek(0)
        magic, cnt = struct.unpack_from("<2I", f.read(16), 0)
        if magic != RDS5_MAGIC:
            return chunks
        toc = struct.unpack_from(f"<{cnt * 2}I", f.read(cnt * 8))
        c0_off = (toc[0] & 0xFFFFFF) * 256
        f.seek(c0_off + 8)
        et_cnt = struct.unpack_from("<I", f.read(4), 0)[0]

        vp = entry.start_vpage
        if entry.entry_index + 1 < et_cnt:
            f.seek(c0_off + 16 + (entry.entry_index + 1) * 16 + 8)
            nvp = struct.unpack_from("<I", f.read(4), 0)[0] & 0x1FFFFF
        else:
            nvp = 0x200000

        for ci in range(1, cnt):
            cw0 = toc[ci * 2]
            cw1 = toc[ci * 2 + 1]
            cvp = ((cw1 & 0x7FFFF) << 2) | (cw0 >> 30)
            if vp <= cvp < nvp:
                off = (cw0 & 0xFFFFFF) * 256
                nxt = (toc[(ci + 1) * 2] & 0xFFFFFF) * 256 if ci + 1 < cnt else file_size
                if nxt > off:
                    f.seek(off)
                    comp_mode = (cw0 >> 26) & 0xF
                    chunks.append((cvp, comp_mode, f.read(nxt - off)))
    return chunks
