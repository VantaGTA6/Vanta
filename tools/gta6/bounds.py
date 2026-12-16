"""GTA VI (RAGE 9) phBound collision hierarchy decoder (Composite, Capsule, Box, Sphere, Cylinder)."""

from __future__ import annotations

import math
import struct
from dataclasses import dataclass, field
from typing import List, Optional, Tuple

import numpy as np

from .rpf9 import VIRT_BASE

# Verified RAGE 9 phBoundType values (live from owl_skel #ft in packs.rpf)
BOUND_SPHERE = 0
BOUND_CAPSULE = 2
BOUND_BOX = 3
BOUND_GEOMETRY = 4
BOUND_CYLINDER = 5
BOUND_COMPOSITE = 6
BOUND_BVH = 8

BOUND_TYPE_NAMES = {
    BOUND_SPHERE: "Sphere",
    BOUND_CAPSULE: "Capsule",
    BOUND_BOX: "Box",
    BOUND_GEOMETRY: "Geometry",
    BOUND_CYLINDER: "Cylinder",
    BOUND_COMPOSITE: "Composite",
    BOUND_BVH: "BVH",
}


@dataclass
class DecodedBound:
    bound_type: int
    type_name: str
    offset: int
    sphere_radius: float
    box_min: Tuple[float, float, float]
    box_max: Tuple[float, float, float]
    box_center: Tuple[float, float, float]
    sphere_center: Tuple[float, float, float]
    margin: float
    mass: float
    capsule_radius: float = 0.0
    capsule_length: float = 0.0
    transform: Optional[np.ndarray] = None  # (4, 4) float32 row-major local->parent
    children: List["DecodedBound"] = field(default_factory=list)


def _vptr(d1: bytes, off: int) -> int:
    if off < 0 or off + 8 > len(d1):
        return -1
    p = struct.unpack_from("<Q", d1, off)[0]
    if VIRT_BASE <= p < VIRT_BASE + len(d1):
        return p - VIRT_BASE
    return -1


def _is_valid_bound_header(d1: bytes, off: int) -> bool:
    if off < 0 or off + 0x70 > len(d1):
        return False
    q0, q1 = struct.unpack_from("<2Q", d1, off)
    if q0 != 0 or q1 != 0:
        return False
    bt = d1[off + 0x10]
    if bt not in BOUND_TYPE_NAMES:
        return False
    rad = struct.unpack_from("<f", d1, off + 0x14)[0]
    if not (math.isfinite(rad) and 1e-4 < rad < 1e5):
        return False
    bmax = struct.unpack_from("<3f", d1, off + 0x20)
    bmin = struct.unpack_from("<3f", d1, off + 0x30)
    if not all(math.isfinite(v) and abs(v) < 1e5 for v in bmax + bmin):
        return False
    if not all(bmax[k] >= bmin[k] - 1e-3 for k in range(3)):
        return False
    return True


def _decode_bound_at(d1: bytes, off: int, depth: int = 0) -> Optional[DecodedBound]:
    if depth > 4 or not _is_valid_bound_header(d1, off):
        return None

    bt = d1[off + 0x10]
    rad = struct.unpack_from("<f", d1, off + 0x14)[0]
    bmax = struct.unpack_from("<3f", d1, off + 0x20)
    margin = struct.unpack_from("<f", d1, off + 0x2C)[0]
    bmin = struct.unpack_from("<3f", d1, off + 0x30)
    bctr = struct.unpack_from("<3f", d1, off + 0x40)
    sctr = struct.unpack_from("<3f", d1, off + 0x50)
    mass = struct.unpack_from("<f", d1, off + 0x6C)[0]

    b = DecodedBound(
        bound_type=bt,
        type_name=BOUND_TYPE_NAMES.get(bt, f"Type{bt}"),
        offset=off,
        sphere_radius=rad,
        box_min=bmin,
        box_max=bmax,
        box_center=bctr,
        sphere_center=sctr,
        margin=margin,
        mass=mass,
    )

    if bt == BOUND_CAPSULE and off + 0x80 <= len(d1):
        # Verified on owl_skel #ft: +0x70 margin, +0x74 radius, +0x78 length (along Y)
        b.capsule_radius = struct.unpack_from("<f", d1, off + 0x74)[0]
        b.capsule_length = struct.unpack_from("<f", d1, off + 0x78)[0]

    elif bt == BOUND_COMPOSITE and off + 0xA8 <= len(d1):
        bptr = _vptr(d1, off + 0x70)
        mptr = _vptr(d1, off + 0x78)
        if mptr < 0:
            mptr = _vptr(d1, off + 0x80)
        max_n, num_n = struct.unpack_from("<2H", d1, off + 0x98)
        count = num_n if num_n > 0 else max_n
        if bptr >= 0 and 0 < count <= 2048 and bptr + count * 8 <= len(d1):
            for i in range(count):
                cp = _vptr(d1, bptr + i * 8)
                if cp < 0:
                    continue
                child = _decode_bound_at(d1, cp, depth + 1)
                if child is None:
                    continue
                if mptr >= 0 and mptr + (i + 1) * 64 <= len(d1):
                    mat = np.frombuffer(d1, dtype="<f4", count=16, offset=mptr + i * 64).reshape(4, 4).copy()
                    mat[0, 3] = 0.0
                    mat[1, 3] = 0.0
                    mat[2, 3] = 0.0
                    mat[3, 3] = 1.0
                    child.transform = mat
                b.children.append(child)

    return b


def decode_bounds(d1: bytes) -> Optional[DecodedBound]:
    """Decode root phBound from either a standalone .#bn or a Fragment (#ft) virtual buffer."""
    # 1) Direct standalone phBound at offset 0
    if _is_valid_bound_header(d1, 0):
        return _decode_bound_at(d1, 0)

    # 2) Fragment (#ft): d1+0x10 -> fragPhysicsLODGroup -> +0x20 -> phBoundComposite
    phys_grp = _vptr(d1, 0x10)
    if phys_grp >= 0:
        for cand_off in (0x20, 0x18, 0x28):
            bp = _vptr(d1, phys_grp + cand_off)
            if bp >= 0 and _is_valid_bound_header(d1, bp):
                return _decode_bound_at(d1, bp)

    # 3) Fallback scan for phBoundComposite (type=6) inside d1
    for off in range(0, len(d1) - 0xB0, 16):
        if d1[off + 0x10] == BOUND_COMPOSITE and _is_valid_bound_header(d1, off):
            b = _decode_bound_at(d1, off)
            if b and len(b.children) > 0:
                return b
    return None
