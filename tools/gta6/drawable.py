"""RAGE 9 Drawable / Ped / Fragment geometry, vertex stream, normal, and meshlet decoder."""

from __future__ import annotations

import struct
from dataclasses import dataclass, field
from typing import Dict, List, Optional, Tuple

import numpy as np

from .rpf9 import PHYS_BASE, VIRT_BASE
from .skeleton import DecodedSkeleton, decode_skeleton

# Deterministic model-space axis permutation keyed by qb+0x6C (MinorAxis: 0=X, 1=Y, 2=Z).
# Verified 32/32 geometries against Model0 AABB (max error 2.9e-5 m) and octahedral normals (dot +0.98..1.00).
MINOR_AXIS_PERM: Dict[int, Tuple[int, int, int]] = {
    0: (2, 1, 0),
    1: (1, 2, 0),
    2: (0, 1, 2),
}


@dataclass
class DecodedGeometry:
    name: str
    geom_index: int
    shader_index: int
    render_bucket: int
    minor_axis: int
    positions: np.ndarray               # (V, 3) float32, model space (X, Y, Z)
    triangles: np.ndarray               # (T, 3) uint32, CCW outward winding
    normals: np.ndarray                 # (V, 3) float32, model space (from slot[2] or smooth fallback)
    normals_from_game: bool             # True if decoded from slot[2], False if computed
    lod_index: int = 0
    tangents: Optional[np.ndarray] = None  # (V, 4) float32, (Tx, Ty, Tz, bitangent_sign)
    uv0: Optional[np.ndarray] = None    # (V, 2) float32, OpenGL V flipped (1 - v)
    uv1: Optional[np.ndarray] = None    # (V, 2) float32
    color0: Optional[np.ndarray] = None # (V, 4) uint8 RGBA
    joints0: Optional[np.ndarray] = None   # (V, 4) uint16
    joints1: Optional[np.ndarray] = None   # (V, 4) uint16
    weights0: Optional[np.ndarray] = None  # (V, 4) uint8 (sum(w0+w1) == 255)
    weights1: Optional[np.ndarray] = None  # (V, 4) uint8
    bone_palette: Optional[List[int]] = None  # sorted u32 Jenkins bone hashes (m0+0x28)
    qb_offset: int = 0
    mo_offset: int = 0
    slots: Dict[int, Tuple[int, int, int]] = field(default_factory=dict)  # slot -> (off, fmt, bpe)


@dataclass
class DecodedDrawable:
    name: str
    layout_kind: str  # 'world' | 'fragment' | 'ped' | 'phys_scan'
    geometries: List[DecodedGeometry]
    shader_samplers: Dict[int, Dict[int, int]]  # shader_idx -> {slot_k: hash64}
    shader_effects: Dict[int, int] = field(default_factory=dict)  # shader_idx -> effect_id (p20[0])
    lod_dists: Tuple[float, float, float, float] = (9998.0, 9998.0, 9998.0, 9998.0)
    skeleton: Optional[DecodedSkeleton] = None


def _vptr(d1: bytes, q: int) -> Optional[int]:
    if VIRT_BASE <= q < VIRT_BASE + len(d1):
        return q - VIRT_BASE
    return None


def _pptr(d2: bytes, q: int) -> Optional[int]:
    if PHYS_BASE <= q < PHYS_BASE + len(d2):
        return q - PHYS_BASE
    return None


def decode_meshlet(d2: bytes, mo: int, vert_count: int) -> Optional[np.ndarray]:
    """Decode RAGE 9 meshlet table at physical offset `mo` into (T, 3) uint32 triangle indices."""
    if mo < 0 or mo + 28 > len(d2):
        return None
    w0, total_prims, total_remap = struct.unpack_from("<3I", d2, mo)
    if (w0 & 0xFFFF0000) != 0x80000000:
        return None
    mc = w0 & 0xFFFF
    if mc < 1 or mc > 10000 or total_prims < 1 or total_prims > 500000 or total_remap < 1 or total_remap > 500000:
        return None

    entries_off = mo + 12
    prims_off = entries_off + mc * 16
    remap_off = prims_off + total_prims * 4
    if remap_off + total_remap * 2 > len(d2):
        return None
    if struct.unpack_from("<I", d2, entries_off + 4)[0] != 0:
        return None
    if (struct.unpack_from("<I", d2, prims_off)[0] >> 21) != 0:
        return None

    remap = np.frombuffer(d2, dtype="<u2", count=total_remap, offset=remap_off)
    if int(remap.max()) >= vert_count:
        return None

    prims = np.frombuffer(d2, dtype="<u4", count=total_prims, offset=prims_off)
    entries_u0 = np.frombuffer(d2, dtype="<u4", count=mc * 4, offset=entries_off)[1::4]

    tris = np.empty((total_prims, 3), dtype=np.uint32)
    prev_v = prev_p = v_carry = p_carry = 0
    for mi in range(mc):
        u0 = int(entries_u0[mi])
        vl = u0 & 0xFFFF
        pl = u0 >> 16
        if vl < prev_v:
            v_carry += 0x10000
        if pl < prev_p:
            p_carry += 0x10000
        prev_v, prev_p = vl, pl
        vo = v_carry + vl
        po = p_carry + pl
        if mi + 1 < mc:
            npl = int(entries_u0[mi + 1]) >> 16
            npo = p_carry + (0x10000 if npl < pl else 0) + npl
        else:
            npo = total_prims

        if npo <= po or npo > total_prims:
            return None
        sl = prims[po:npo]
        if np.any((sl >> 21) != mi):
            return None
        la = sl & 0x7F
        lb = (sl >> 7) & 0x7F
        lc = (sl >> 14) & 0x7F
        if vo + int(max(la.max(), lb.max(), lc.max())) >= total_remap:
            return None
        tris[po:npo, 0] = remap[vo + la]
        tris[po:npo, 1] = remap[vo + lb]
        tris[po:npo, 2] = remap[vo + lc]

    return tris


def _oct_decode_xy(ox: np.ndarray, oy: np.ndarray) -> np.ndarray:
    nz = 1.0 - np.abs(ox) - np.abs(oy)
    t = np.maximum(-nz, 0.0)
    nx = ox + np.where(ox >= 0.0, -t, t)
    ny = oy + np.where(oy >= 0.0, -t, t)
    n = np.stack((nx, ny, nz), axis=-1)
    lens = np.linalg.norm(n, axis=1, keepdims=True)
    return (n / np.maximum(1e-8, lens)).astype(np.float32)


def _decode_duff_tangent(normals: np.ndarray, u32: np.ndarray) -> np.ndarray:
    n = normals.astype(np.float64)
    s = np.where(n[:, 2] >= 0.0, 1.0, -1.0)
    a = -1.0 / (s + n[:, 2])
    b = n[:, 0] * n[:, 1] * a
    b1 = np.stack((1.0 + s * n[:, 0] * n[:, 0] * a, s * b, -s * n[:, 0]), axis=-1)
    b2 = np.stack((b, s + n[:, 1] * n[:, 1] * a, -n[:, 1]), axis=-1)
    ang = ((u32 >> 20) & 0x3FF).astype(np.float64) * (2.0 * np.pi / 1023.0)
    t = b1 * np.cos(ang)[:, None] - b2 * np.sin(ang)[:, None]
    t /= np.maximum(1e-9, np.linalg.norm(t, axis=1, keepdims=True))
    w = np.where(((u32 >> 30) & 1) == 1, 1.0, -1.0)
    return np.concatenate((t, w[:, None]), axis=-1).astype(np.float32)


def _decode_slot2_tbn(d2: bytes, base: int, vc: int, bpe: int) -> Tuple[np.ndarray, np.ndarray]:
    """Decode RAGE 9 slot[2] (fl=0x021) packed TBN frame (4B or 8B non-interleaved).

    - First vc*4 bytes (u32_a):
      - bit 31 == 1: oct_u10_10 normal (bits 0..19) + 10b Duff ONB tangent angle (bits 20..29) + bit 30 handedness.
      - bit 31 == 0: oct_u8_8 normal (bytes 0..1).
    - If bpe == 8, second vc*4 bytes (u32_b): explicit R10G10B10A2 tangent (Tx, Ty, Tz, top2==0 ? +1 : -1).
    """
    u32_a = np.frombuffer(d2, dtype="<u4", count=vc, offset=base)
    m_hi = (u32_a >> 31) == 1

    # Decode both paths vectorized and select by bit 31
    n_10 = _oct_decode_xy(
        (u32_a & 0x3FF).astype(np.float32) / 511.5 - 1.0,
        ((u32_a >> 10) & 0x3FF).astype(np.float32) / 511.5 - 1.0,
    )
    n_8 = _oct_decode_xy(
        (u32_a & 0xFF).astype(np.float32) / 127.5 - 1.0,
        ((u32_a >> 8) & 0xFF).astype(np.float32) / 127.5 - 1.0,
    )
    normals = np.where(m_hi[:, None], n_10, n_8).astype(np.float32)
    tangents = _decode_duff_tangent(normals, u32_a)

    if bpe == 8 and base + vc * 8 <= len(d2):
        u32_b = np.frombuffer(d2, dtype="<u4", count=vc, offset=base + vc * 4)
        tx = (u32_b & 0x3FF).astype(np.float64) / 511.5 - 1.0
        ty = ((u32_b >> 10) & 0x3FF).astype(np.float64) / 511.5 - 1.0
        tz = ((u32_b >> 20) & 0x3FF).astype(np.float64) / 511.5 - 1.0
        tv = np.stack((tx, ty, tz), axis=-1)
        # Gram-Schmidt orthogonalize explicit tangent against decoded normal
        nf = normals.astype(np.float64)
        tv = tv - np.sum(tv * nf, axis=1, keepdims=True) * nf
        tv /= np.maximum(1e-9, np.linalg.norm(tv, axis=1, keepdims=True))
        tw = np.where(((u32_b >> 30) & 3) == 0, 1.0, -1.0)
        tangents = np.concatenate((tv, tw[:, None]), axis=-1).astype(np.float32)

    return normals, tangents


def compute_smooth_normals(positions: np.ndarray, triangles: np.ndarray) -> np.ndarray:
    gn = np.zeros_like(positions, dtype=np.float32)
    p0 = positions[triangles[:, 0]]
    p1 = positions[triangles[:, 1]]
    p2 = positions[triangles[:, 2]]
    fn = np.cross(p1 - p0, p2 - p0)
    np.add.at(gn, triangles[:, 0], fn)
    np.add.at(gn, triangles[:, 1], fn)
    np.add.at(gn, triangles[:, 2], fn)
    lens = np.linalg.norm(gn, axis=1, keepdims=True)
    return (gn / np.maximum(1e-8, lens)).astype(np.float32)


def _decode_uv(d2: bytes, base: int, vc: int, bpe: int) -> Optional[np.ndarray]:
    if base + vc * bpe > len(d2):
        return None
    if bpe == 8:
        uv = np.frombuffer(d2, dtype="<f4", count=vc * 2, offset=base).reshape(vc, 2).copy()
    elif bpe == 4:
        raw = np.frombuffer(d2, dtype="<i2", count=vc * 2, offset=base).reshape(vc, 2)
        uv = raw.astype(np.float32) / 8192.0
    else:
        return None
    uv[:, 1] = 1.0 - uv[:, 1]
    return uv


def decode_quantized_geometry(
    d2: bytes,
    qb: int,
    mo: int,
    name: str,
    geom_index: int = 0,
    shader_index: int = 0,
    render_bucket: int = 1,
) -> Optional[DecodedGeometry]:
    """Decode one quantized vertex block + meshlet pair into a DecodedGeometry."""
    if qb < 0 or qb + 0x90 > len(d2):
        return None

    ox, oy, oz, minor_axis = struct.unpack_from("<3fI", d2, qb + 0x60)
    sx, sy, sz, v4 = struct.unpack_from("<4f", d2, qb + 0x70)
    if minor_axis > 2 or abs(v4 - 4.0) > 0.01:
        return None

    words = [
        (wi, struct.unpack_from("<I", d2, qb + wi * 4)[0])
        for wi in range(16)
    ]
    nz = sorted(
        [(wi, (w >> 9) * 4, w & 0x1FF) for wi, w in words if w != 0],
        key=lambda x: x[1],
    )
    if len(nz) < 2 or nz[0][0] != 0 or nz[0][1] != 0x80:
        return None
    vc = (nz[1][1] - 0x80) // 8
    if vc < 3 or qb + nz[1][1] > len(d2):
        return None

    tris = decode_meshlet(d2, mo, vc)
    if tris is None or len(tris) == 0:
        return None

    # Vectorized 24/24/16 position unpack + MinorAxis deterministic permutation
    pos_bytes = np.frombuffer(d2, dtype=np.uint8, count=vc * 8, offset=qb + 0x80).reshape(vc, 8).astype(np.uint32)
    ix = pos_bytes[:, 1] | (pos_bytes[:, 2] << 8) | (pos_bytes[:, 3] << 16)
    iy = pos_bytes[:, 0] | (pos_bytes[:, 4] << 8) | (pos_bytes[:, 5] << 16)
    iz = pos_bytes[:, 6] | (pos_bytes[:, 7] << 8)

    p0 = ox + ix.astype(np.float64) * sx
    p1 = oy + iy.astype(np.float64) * sy
    p2 = oz + iz.astype(np.float64) * sz
    raw_pts = np.stack((p0, p1, p2), axis=-1).astype(np.float32)
    perm = MINOR_AXIS_PERM[minor_axis]
    positions = np.ascontiguousarray(raw_pts[:, perm])

    # Build slot table with inferred bytes-per-element
    slots: Dict[int, Tuple[int, int, int]] = {}
    for idx, (wi, off_b, fmt) in enumerate(nz):
        if idx + 1 < len(nz):
            bpe = (nz[idx + 1][1] - off_b) // vc
        else:
            bpe = 8 if fmt == 0x042 else 4
        slots[wi] = (off_b, fmt, bpe)

    # Normals & Tangents: decode slot[2] (4B or 8B TBN), else smooth geometric normals
    normals_from_game = False
    normals: Optional[np.ndarray] = None
    tangents: Optional[np.ndarray] = None
    if 2 in slots:
        s2_off, _, s2_bpe = slots[2]
        if s2_bpe in (4, 8) and qb + s2_off + vc * s2_bpe <= len(d2):
            normals, tangents = _decode_slot2_tbn(d2, qb + s2_off, vc, s2_bpe)
            normals_from_game = True
    if normals is None:
        normals = compute_smooth_normals(positions, tris)

    # UVs: slot 3 (UV0), slot 4 (UV1)
    uv0 = _decode_uv(d2, qb + slots[3][0], vc, slots[3][2]) if 3 in slots else None
    uv1 = _decode_uv(d2, qb + slots[4][0], vc, slots[4][2]) if 4 in slots else None
    if uv0 is None and uv1 is not None:
        uv0, uv1 = uv1, None

    # Vertex color 0 (slot 1, RGBA8)
    color0 = None
    if 1 in slots and slots[1][2] == 4 and qb + slots[1][0] + vc * 4 <= len(d2):
        color0 = np.frombuffer(d2, dtype=np.uint8, count=vc * 4, offset=qb + slots[1][0]).reshape(vc, 4).copy()

    # Skinning: weights (slots 6, 7) and bone indices (slots 8, 9)
    weights0 = weights1 = joints0 = joints1 = None
    if 6 in slots and slots[6][2] == 4 and qb + slots[6][0] + vc * 4 <= len(d2):
        weights0 = np.frombuffer(d2, dtype=np.uint8, count=vc * 4, offset=qb + slots[6][0]).reshape(vc, 4).copy()
    if 7 in slots and slots[7][2] == 4 and qb + slots[7][0] + vc * 4 <= len(d2):
        weights1 = np.frombuffer(d2, dtype=np.uint8, count=vc * 4, offset=qb + slots[7][0]).reshape(vc, 4).copy()
    if 8 in slots and qb + slots[8][0] + vc * slots[8][2] <= len(d2):
        if slots[8][2] == 4:
            joints0 = np.frombuffer(d2, dtype=np.uint8, count=vc * 4, offset=qb + slots[8][0]).reshape(vc, 4).astype(np.uint16)
        elif slots[8][2] >= 8:
            joints0 = np.frombuffer(d2, dtype="<u2", count=vc * (slots[8][2] // 2), offset=qb + slots[8][0]).reshape(vc, -1)[:, :4].copy()
    if 9 in slots and qb + slots[9][0] + vc * slots[9][2] <= len(d2):
        if slots[9][2] == 4:
            joints1 = np.frombuffer(d2, dtype=np.uint8, count=vc * 4, offset=qb + slots[9][0]).reshape(vc, 4).astype(np.uint16)
        elif slots[9][2] >= 8:
            joints1 = np.frombuffer(d2, dtype="<u2", count=vc * (slots[9][2] // 2), offset=qb + slots[9][0]).reshape(vc, -1)[:, :4].copy()

    return DecodedGeometry(
        name=name,
        geom_index=geom_index,
        shader_index=shader_index,
        render_bucket=render_bucket,
        minor_axis=minor_axis,
        positions=positions,
        triangles=tris,
        normals=normals,
        normals_from_game=normals_from_game,
        tangents=tangents,
        uv0=uv0,
        uv1=uv1,
        color0=color0,
        joints0=joints0,
        joints1=joints1,
        weights0=weights0,
        weights1=weights1,
        qb_offset=qb,
        mo_offset=mo,
        slots=slots,
    )


def _extract_shader_samplers(d1: bytes, sp: int) -> Dict[int, int]:
    slots: Dict[int, int] = {}
    if sp is None or sp + 0x18 > len(d1):
        return slots
    p10 = _vptr(d1, struct.unpack_from("<Q", d1, sp + 0x10)[0])
    if p10 is None:
        return slots
    for k in range(16):
        if p10 + (k + 1) * 8 > len(d1):
            break
        pq = _vptr(d1, struct.unpack_from("<Q", d1, p10 + k * 8)[0])
        if pq is not None and pq + 0x50 <= len(d1):
            tp = _vptr(d1, struct.unpack_from("<Q", d1, pq + 0x30)[0])
            if tp is not None and tp + 0x18 <= len(d1):
                h64 = struct.unpack_from("<Q", d1, tp + 0x08)[0]
                if h64 != 0:
                    slots[k] = h64
    return slots


def _extract_bone_palette(d1: bytes, m0: int) -> Optional[List[int]]:
    if m0 is None or m0 + 0x30 > len(d1):
        return None
    pal_cnt = struct.unpack_from("<H", d1, m0 + 0x14)[0]
    pal_ptr = _vptr(d1, struct.unpack_from("<Q", d1, m0 + 0x28)[0])
    if pal_ptr is None or pal_cnt == 0 or pal_cnt > 1024 or pal_ptr + pal_cnt * 4 > len(d1):
        return None
    return list(struct.unpack_from(f"<{pal_cnt}I", d1, pal_ptr))


def _extract_shader_effect_id(d1: bytes, sp: int) -> int:
    if sp is None or sp + 0x28 > len(d1):
        return 0
    p20 = _vptr(d1, struct.unpack_from("<Q", d1, sp + 0x20)[0])
    if p20 is None or p20 + 4 > len(d1):
        return 0
    return struct.unpack_from("<I", d1, p20)[0]


def _decode_lod_drawable_at(
    d1: bytes,
    d2: bytes,
    drw_off: int,
    name: str,
    layout_kind: str,
    skel: Optional[DecodedSkeleton],
) -> Optional[DecodedDrawable]:
    if drw_off < 0 or drw_off + 0x58 > len(d1):
        return None
    lg = _vptr(d1, struct.unpack_from("<Q", d1, drw_off + 0x50)[0])
    if lg is None or lg + 16 > len(d1):
        return None

    shader_samplers: Dict[int, Dict[int, int]] = {}
    shader_effects: Dict[int, int] = {}
    buckets: Dict[int, int] = {}

    sg = _vptr(d1, struct.unpack_from("<Q", d1, drw_off + 0x10)[0])
    sh_arr = _vptr(d1, struct.unpack_from("<Q", d1, sg + 0x10)[0]) if (sg is not None and sg + 0x1A <= len(d1)) else None
    sh_cnt = struct.unpack_from("<H", d1, sg + 0x18)[0] if (sg is not None and sg + 0x1A <= len(d1)) else 0
    if sh_arr is not None:
        for si in range(min(sh_cnt, 256)):
            if sh_arr + (si + 1) * 8 > len(d1):
                break
            sp = _vptr(d1, struct.unpack_from("<Q", d1, sh_arr + si * 8)[0])
            if sp is not None:
                shader_samplers[si] = _extract_shader_samplers(d1, sp)
                shader_effects[si] = _extract_shader_effect_id(d1, sp)
                if sp + 0x3C <= len(d1):
                    buckets[si] = d1[sp + 0x3B]

    lod_dists = struct.unpack_from("<4f", d1, drw_off + 0x70) if drw_off + 0x80 <= len(d1) else (9998.0, 9998.0, 9998.0, 9998.0)

    geoms: List[DecodedGeometry] = []
    for lod in range(4):
        slot_off = lg + lod * 16
        if slot_off + 12 > len(d1):
            break
        m_arr = _vptr(d1, struct.unpack_from("<Q", d1, slot_off)[0])
        m_cnt = struct.unpack_from("<H", d1, slot_off + 8)[0]
        if m_arr is None or m_cnt == 0 or m_cnt > 64:
            continue
        for mi in range(m_cnt):
            if m_arr + (mi + 1) * 8 > len(d1):
                break
            mp = _vptr(d1, struct.unpack_from("<Q", d1, m_arr + mi * 8)[0])
            if mp is None or mp + 0x28 > len(d1):
                continue
            ga = _vptr(d1, struct.unpack_from("<Q", d1, mp + 8)[0])
            g_cnt = struct.unpack_from("<H", d1, mp + 16)[0]
            sh_map_off = _vptr(d1, struct.unpack_from("<Q", d1, mp + 0x20)[0])
            if ga is None or g_cnt == 0 or g_cnt > 256:
                continue
            pal = _extract_bone_palette(d1, mp)
            for gi in range(g_cnt):
                if ga + (gi + 1) * 8 > len(d1):
                    break
                gp = _vptr(d1, struct.unpack_from("<Q", d1, ga + gi * 8)[0])
                if gp is None or gp + 0x48 > len(d1):
                    continue
                vb = _vptr(d1, struct.unpack_from("<Q", d1, gp + 8)[0])
                p40 = _vptr(d1, struct.unpack_from("<Q", d1, gp + 0x40)[0])
                mh = _vptr(d1, struct.unpack_from("<Q", d1, p40)[0]) if (p40 is not None and p40 + 8 <= len(d1)) else None
                if vb is None or mh is None or vb + 0x20 > len(d1) or mh + 0x20 > len(d1):
                    continue
                qb = _pptr(d2, struct.unpack_from("<Q", d1, vb + 0x18)[0])
                mo = _pptr(d2, struct.unpack_from("<Q", d1, mh + 0x18)[0])
                if qb is None or mo is None:
                    continue
                sh_idx = struct.unpack_from("<H", d1, sh_map_off + gi * 2)[0] if (sh_map_off is not None and sh_map_off + (gi + 1) * 2 <= len(d1)) else 0
                suffix = f"_l{lod}" if lod > 0 else ""
                g = decode_quantized_geometry(
                    d2, qb, mo,
                    name=f"{name}{suffix}_g{gi:02d}_sh{sh_idx:02d}",
                    geom_index=gi,
                    shader_index=sh_idx,
                    render_bucket=buckets.get(sh_idx, 1),
                )
                if g is not None:
                    g.lod_index = lod
                    g.bone_palette = pal
                    geoms.append(g)

    if not geoms:
        return None
    return DecodedDrawable(
        name=name,
        layout_kind=layout_kind,
        geometries=geoms,
        shader_samplers=shader_samplers,
        shader_effects=shader_effects,
        lod_dists=lod_dists,
        skeleton=skel,
    )


def decode_drawable(d1: bytes, d2: bytes, name: str = "gta6_drawable") -> DecodedDrawable:
    """Decode a full (d1, d2) RAGE 9 resource (world drawable, fragment #ft, OR ped component)."""
    skel = decode_skeleton(d1, name=name)

    # 1) World Drawable layout (LodGroup @ d1+0x50, ShaderGroup @ d1+0x10)
    res = _decode_lod_drawable_at(d1, d2, 0, name, "world", skel)
    if res is not None:
        return res

    # 2) Fragment (#ft) layout (Drawable @ d1+0x18 -> LodGroup @ drw+0x50)
    if len(d1) >= 0x20:
        frag_drw = _vptr(d1, struct.unpack_from("<Q", d1, 0x18)[0])
        if frag_drw is not None:
            res = _decode_lod_drawable_at(d1, d2, frag_drw, name, "fragment", skel)
            if res is not None:
                return res

    # 3) Ped Component layout (PedDrawable @ d1+0x30)
    if len(d1) >= 0x38:
        p30 = _vptr(d1, struct.unpack_from("<Q", d1, 0x30)[0])
        if p30 is not None and p30 + 0x18 <= len(d1):
            sh_p = _vptr(d1, struct.unpack_from("<Q", d1, p30 + 8)[0])
            m0 = _vptr(d1, struct.unpack_from("<Q", d1, p30 + 16)[0])
            shader_samplers: Dict[int, Dict[int, int]] = {}
            shader_effects: Dict[int, int] = {}
            if sh_p is not None:
                shader_samplers[0] = _extract_shader_samplers(d1, sh_p)
                shader_effects[0] = _extract_shader_effect_id(d1, sh_p)
            if m0 is not None and m0 + 0x18 <= len(d1):
                ga = _vptr(d1, struct.unpack_from("<Q", d1, m0 + 8)[0])
                g_cnt = struct.unpack_from("<H", d1, m0 + 16)[0]
                if ga is not None and 0 < g_cnt <= 256:
                    pal = _extract_bone_palette(d1, m0)
                    geoms: List[DecodedGeometry] = []
                    for gi in range(g_cnt):
                        gp = _vptr(d1, struct.unpack_from("<Q", d1, ga + gi * 8)[0])
                        if gp is None or gp + 0x48 > len(d1):
                            continue
                        vb = _vptr(d1, struct.unpack_from("<Q", d1, gp + 8)[0])
                        p40 = _vptr(d1, struct.unpack_from("<Q", d1, gp + 0x40)[0])
                        mh = _vptr(d1, struct.unpack_from("<Q", d1, p40)[0]) if p40 is not None else None
                        if vb is None or mh is None or vb + 0x20 > len(d1) or mh + 0x20 > len(d1):
                            continue
                        qb = _pptr(d2, struct.unpack_from("<Q", d1, vb + 0x18)[0])
                        mo = _pptr(d2, struct.unpack_from("<Q", d1, mh + 0x18)[0])
                        if qb is None or mo is None:
                            continue
                        g = decode_quantized_geometry(
                            d2, qb, mo,
                            name=f"{name}_g{gi}",
                            geom_index=gi,
                            shader_index=0,
                            render_bucket=1,
                        )
                        if g is not None:
                            g.bone_palette = pal
                            geoms.append(g)
                    if geoms:
                        return DecodedDrawable(
                            name=name,
                            layout_kind="ped",
                            geometries=geoms,
                            shader_samplers=shader_samplers,
                            shader_effects=shader_effects,
                            skeleton=skel,
                        )

    # Fallback: scan physical buffer d2 directly
    return decode_physical_scan(d2, name=name)


def decode_physical_scan(d2: bytes, name: str = "gta6_phys") -> DecodedDrawable:
    """Fallback decoder when only physical segment d2 is available (no d1 pointer table)."""
    qbs: List[Tuple[int, int]] = []
    for o in range(0, len(d2) - 0x90, 16):
        fl = struct.unpack_from("<I", d2, o + 0x6C)[0]
        v4 = struct.unpack_from("<f", d2, o + 0x7C)[0]
        if fl > 2 or abs(v4 - 4.0) > 0.01:
            continue
        words = [struct.unpack_from("<I", d2, o + i)[0] for i in range(0, 0x40, 4)]
        offs = sorted((w >> 9) * 4 for w in words if w != 0)
        if len(offs) >= 2 and offs[0] == 0x80 and o + offs[1] <= len(d2):
            vc = (offs[1] - 0x80) // 8
            if vc >= 3:
                qbs.append((o, vc))

    mos: List[Tuple[int, int, int, int]] = []
    for mo in range(0, len(d2) - 28, 8):
        w0, tp, tr = struct.unpack_from("<3I", d2, mo)
        if (w0 & 0xFFFF0000) != 0x80000000:
            continue
        mc = w0 & 0xFFFF
        if 1 <= mc <= 10000 and 1 <= tp <= 500000 and 1 <= tr <= 500000:
            if mo + 12 + mc * 16 + tp * 4 + tr * 2 <= len(d2) and struct.unpack_from("<I", d2, mo + 16)[0] == 0:
                mos.append((mo, mc, tp, tr))

    used = set()
    geoms: List[DecodedGeometry] = []
    for qi, (qb, vc) in enumerate(qbs):
        nxt_qb = qbs[qi + 1][0] if qi + 1 < len(qbs) else len(d2)
        cands = [m for m in mos if m[0] not in used and qb + 0x80 <= m[0] < nxt_qb]
        cands += [m for m in mos if m[0] not in used and not (qb + 0x80 <= m[0] < nxt_qb)]
        for mo, _, _, _ in cands:
            g = decode_quantized_geometry(d2, qb, mo, name=f"{name}_sub{len(geoms):02d}", geom_index=len(geoms))
            if g is not None and int(g.triangles.max()) >= vc - 16:
                used.add(mo)
                geoms.append(g)
                break
    return DecodedDrawable(name=name, layout_kind="phys_scan", geometries=geoms, shader_samplers={})
