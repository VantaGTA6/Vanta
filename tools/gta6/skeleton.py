"""RAGE 9 crSkeletonData (Rsc9Skeleton) parser for Fragment (#ft) and Drawable (#dr) resources."""

from __future__ import annotations

import struct
from dataclasses import dataclass
from typing import Dict, List, Optional, Tuple

import numpy as np

from .rpf9 import VIRT_BASE


@dataclass(frozen=True)
class SkeletonBone:
    index: int
    name: str
    hash32: int
    tag16: int
    parent_index: int
    rotation: Tuple[float, float, float, float]  # (x, y, z, w)
    position: Tuple[float, float, float]
    scale: Tuple[float, float, float]
    inv_bind_matrix: np.ndarray  # (4, 4) float32 row-major (vector * M)


@dataclass
class DecodedSkeleton:
    name: str
    bones: List[SkeletonBone]
    hash_to_index: Dict[int, int]

    def remap_palette(self, palette_hashes: List[int]) -> np.ndarray:
        return np.array([self.hash_to_index.get(h, 0) for h in palette_hashes], dtype=np.uint16)


def _vptr(d1: bytes, q: int) -> Optional[int]:
    if VIRT_BASE <= q < VIRT_BASE + len(d1):
        return q - VIRT_BASE
    return None


def _read_cstr(d1: bytes, off: Optional[int], fallback: str) -> str:
    if off is None or off < 0 or off >= len(d1):
        return fallback
    end = d1.find(b"\x00", off, min(len(d1), off + 128))
    if end <= off:
        return fallback
    return d1[off:end].decode("ascii", errors="ignore") or fallback


def _try_parse_skeleton_at(d1: bytes, skel_off: int, name: str) -> Optional[DecodedSkeleton]:
    if skel_off < 0 or skel_off + 0x70 > len(d1):
        return None
    bone_data = _vptr(d1, struct.unpack_from("<Q", d1, skel_off + 0x28)[0])
    inv_mats = _vptr(d1, struct.unpack_from("<Q", d1, skel_off + 0x30)[0])
    parent_ix = _vptr(d1, struct.unpack_from("<Q", d1, skel_off + 0x40)[0])
    bones_cnt = struct.unpack_from("<H", d1, skel_off + 0x6C)[0]
    if bone_data is None or inv_mats is None or parent_ix is None:
        return None
    if bones_cnt < 1 or bones_cnt > 2048:
        return None
    if bone_data + bones_cnt * 0x50 > len(d1) or inv_mats + bones_cnt * 64 > len(d1) or parent_ix + bones_cnt * 2 > len(d1):
        return None

    parents = struct.unpack_from(f"<{bones_cnt}h", d1, parent_ix)
    if parents[0] != -1:
        return None

    bones: List[SkeletonBone] = []
    hash_to_index: Dict[int, int] = {}
    for i in range(bones_cnt):
        bo = bone_data + i * 0x50
        rot = struct.unpack_from("<4f", d1, bo)
        pos = struct.unpack_from("<3f", d1, bo + 0x10)
        h32 = struct.unpack_from("<I", d1, bo + 0x1C)[0]
        scl = struct.unpack_from("<3f", d1, bo + 0x20)
        name_ptr = _vptr(d1, struct.unpack_from("<Q", d1, bo + 0x30)[0])
        bname = _read_cstr(d1, name_ptr, f"bone_{i}")
        tag16 = struct.unpack_from("<H", d1, bo + 0x4A)[0]

        mi = np.frombuffer(d1, dtype="<f4", count=16, offset=inv_mats + i * 64).reshape(4, 4).copy()
        mi[:, 3] = [0.0, 0.0, 0.0, 1.0]

        bones.append(
            SkeletonBone(
                index=i,
                name=bname,
                hash32=h32,
                tag16=tag16,
                parent_index=int(parents[i]),
                rotation=rot,
                position=pos,
                scale=scl,
                inv_bind_matrix=mi,
            )
        )
        hash_to_index[h32] = i

    return DecodedSkeleton(name=name, bones=bones, hash_to_index=hash_to_index)


def decode_skeleton(d1: bytes, name: str = "gta6_skeleton") -> Optional[DecodedSkeleton]:
    """Extract Rsc9Skeleton from a Fragment (#ft: d1+0x18->Drawable+0x18) or Drawable (#dr: d1+0x18)."""
    if len(d1) < 0x20:
        return None
    p18 = _vptr(d1, struct.unpack_from("<Q", d1, 0x18)[0])
    if p18 is None:
        return None

    # 1) Direct Drawable -> Skeleton at d1+0x18
    sk = _try_parse_skeleton_at(d1, p18, name)
    if sk is not None:
        return sk

    # 2) Fragment -> Drawable at d1+0x18 -> Skeleton at drw+0x18
    if p18 + 0x20 <= len(d1):
        sk_off = _vptr(d1, struct.unpack_from("<Q", d1, p18 + 0x18)[0])
        if sk_off is not None:
            # Prefer fragment name at d1+0xA8 if available
            if len(d1) >= 0xB0:
                fn_off = _vptr(d1, struct.unpack_from("<Q", d1, 0xA8)[0])
                name = _read_cstr(d1, fn_off, name)
            sk = _try_parse_skeleton_at(d1, sk_off, name)
            if sk is not None:
                return sk

    return None
