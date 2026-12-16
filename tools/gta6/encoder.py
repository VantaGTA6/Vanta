"""RAGE 9 World Drawable encoder (quantized 24/24/16 vertex block + oct_u10_10 Duff TBN + meshlets)."""

from __future__ import annotations

import math
import struct
from typing import Dict, List, Optional, Tuple

import numpy as np

from .drawable import DecodedDrawable, DecodedGeometry
from .rpf9 import PHYS_BASE, VIRT_BASE


def _align(buf: bytearray, align: int = 16) -> None:
    rem = len(buf) % align
    if rem:
        buf.extend(b"\x00" * (align - rem))


def encode_oct10_duff_tbn(normals: np.ndarray, tangents: Optional[np.ndarray] = None) -> np.ndarray:
    """Encode (N, 3) normals and optional (N, 4) tangents into uint32 slot[2] words (bit31=1)."""
    n = normals.astype(np.float64)
    lens = np.linalg.norm(n, axis=1, keepdims=True)
    n = np.where(lens > 1e-6, n / np.maximum(lens, 1e-12), np.array([0.0, 0.0, 1.0]))

    l1 = np.abs(n[:, 0]) + np.abs(n[:, 1]) + np.abs(n[:, 2])
    ox = n[:, 0] / l1
    oy = n[:, 1] / l1
    neg = n[:, 2] < 0.0
    ox_f = np.where(neg, (1.0 - np.abs(oy)) * np.where(ox >= 0.0, 1.0, -1.0), ox)
    oy_f = np.where(neg, (1.0 - np.abs(ox)) * np.where(oy >= 0.0, 1.0, -1.0), oy)

    qx = np.clip(np.rint((ox_f + 1.0) * 511.5), 0, 1023).astype(np.uint32)
    qy = np.clip(np.rint((oy_f + 1.0) * 511.5), 0, 1023).astype(np.uint32)

    qa = np.zeros(len(n), dtype=np.uint32)
    sign_bit = np.ones(len(n), dtype=np.uint32)

    if tangents is not None and len(tangents) == len(n):
        rox = qx.astype(np.float64) / 511.5 - 1.0
        roy = qy.astype(np.float64) / 511.5 - 1.0
        rnz = 1.0 - np.abs(rox) - np.abs(roy)
        rt = np.maximum(-rnz, 0.0)
        nq = np.stack([rox + np.where(rox >= 0.0, -rt, rt), roy + np.where(roy >= 0.0, -rt, rt), rnz], axis=1)
        nq /= np.maximum(np.linalg.norm(nq, axis=1, keepdims=True), 1e-12)

        tv = tangents[:, :3].astype(np.float64)
        tv = tv - np.sum(tv * nq, axis=1, keepdims=True) * nq
        tl = np.linalg.norm(tv, axis=1, keepdims=True)
        tv = np.where(tl > 1e-6, tv / np.maximum(tl, 1e-12), np.array([1.0, 0.0, 0.0]))

        s = np.where(nq[:, 2] >= 0.0, 1.0, -1.0)
        a = -1.0 / (s + nq[:, 2])
        b = nq[:, 0] * nq[:, 1] * a
        b1 = np.stack([1.0 + s * nq[:, 0] * nq[:, 0] * a, s * b, -s * nq[:, 0]], axis=1)
        b2 = np.stack([b, s + nq[:, 1] * nq[:, 1] * a, -nq[:, 1]], axis=1)
        c = np.sum(tv * b1, axis=1)
        sn = -np.sum(tv * b2, axis=1)
        ang = np.mod(np.arctan2(sn, c), 2.0 * math.pi)
        qa = np.clip(np.rint(ang * (1023.0 / (2.0 * math.pi))), 0, 1023).astype(np.uint32)
        sign_bit = np.where(tangents[:, 3] >= 0.0, 1, 0).astype(np.uint32)

    return qx | (qy << 10) | (qa << 20) | (sign_bit << 30) | (np.uint32(1) << 31)


def encode_quantized_vertex_block(g: DecodedGeometry) -> bytes:
    pos = g.positions.astype(np.float64)
    vc = len(pos)
    bmin = pos.min(axis=0)
    bmax = pos.max(axis=0)
    sz_v = bmax - bmin
    minor_axis = int(np.argmin(sz_v))

    if minor_axis == 0:
        p0, p1, p2 = pos[:, 2], pos[:, 1], pos[:, 0]
        ox, oy, oz = float(bmin[2]), float(bmin[1]), float(bmin[0])
        mx0, mx1, mx2 = float(bmax[2]), float(bmax[1]), float(bmax[0])
    elif minor_axis == 1:
        p0, p1, p2 = pos[:, 2], pos[:, 0], pos[:, 1]
        ox, oy, oz = float(bmin[2]), float(bmin[0]), float(bmin[1])
        mx0, mx1, mx2 = float(bmax[2]), float(bmax[0]), float(bmax[1])
    else:
        p0, p1, p2 = pos[:, 0], pos[:, 1], pos[:, 2]
        ox, oy, oz = float(bmin[0]), float(bmin[1]), float(bmin[2])
        mx0, mx1, mx2 = float(bmax[0]), float(bmax[1]), float(bmax[2])

    sx = max((mx0 - ox) / 16777215.0, 1e-9)
    sy = max((mx1 - oy) / 16777215.0, 1e-9)
    sz = max((mx2 - oz) / 65535.0, 1e-9)

    ix = np.clip(np.rint((p0 - ox) / sx), 0, 16777215).astype(np.uint32)
    iy = np.clip(np.rint((p1 - oy) / sy), 0, 16777215).astype(np.uint32)
    iz = np.clip(np.rint((p2 - oz) / sz), 0, 65535).astype(np.uint32)
    u0 = (iy & 0xFF) | ((ix & 0xFFFFFF) << 8)
    u1 = ((iy >> 8) & 0xFFFF) | ((iz & 0xFFFF) << 16)
    pos_packed = np.empty(vc * 2, dtype="<u4")
    pos_packed[0::2] = u0
    pos_packed[1::2] = u1

    out = bytearray(0x80)
    descs = [0] * 16
    descs[0] = ((0x80 // 4) << 9) | 0x042
    out.extend(pos_packed.tobytes())
    _align(out, 4)

    if g.color0 is not None and len(g.color0) == vc:
        descs[1] = ((len(out) // 4) << 9) | 0x026
        out.extend(np.asarray(g.color0, dtype=np.uint8).tobytes())
        _align(out, 4)

    descs[2] = ((len(out) // 4) << 9) | 0x021
    nrm = g.normals if g.normals is not None and len(g.normals) == vc else np.tile(np.array([0.0, 0.0, 1.0], dtype=np.float32), (vc, 1))
    out.extend(encode_oct10_duff_tbn(nrm, g.tangents).astype("<u4").tobytes())
    _align(out, 4)

    if g.uv0 is not None and len(g.uv0) == vc:
        uv = g.uv0.astype(np.float64).copy()
        uv[:, 1] = 1.0 - uv[:, 1]  # convert back from Python OpenGL V-up to RAGE DirectX V-down
        if np.max(np.abs(uv)) <= 3.99:
            descs[3] = ((len(out) // 4) << 9) | 0x028
            out.extend(np.clip(np.rint(uv * 8192.0), -32768, 32767).astype("<i2").tobytes())
        else:
            descs[3] = ((len(out) // 4) << 9) | 0x042
            out.extend(uv.astype("<f4").tobytes())
        _align(out, 4)

    _align(out, 16)
    struct.pack_into("<16I", out, 0, *descs)
    struct.pack_into("<3fI4f", out, 0x60, ox, oy, oz, minor_axis, sx, sy, sz, 4.0)
    return bytes(out)


def encode_meshlets(triangles: np.ndarray) -> bytes:
    """Pack (T, 3) uint16 triangles into RAGE 9 meshlets (<=64 verts, <=126 prims each)."""
    tris = np.asarray(triangles, dtype=np.int32).reshape(-1, 3)
    entries: List[Tuple[int, int, int, int]] = []
    prims: List[int] = []
    remap: List[int] = []
    cur_map: Dict[int, int] = {}
    cur_remap: List[int] = []
    cur_prims: List[Tuple[int, int, int]] = []

    def flush() -> None:
        if not cur_prims:
            return
        mi = len(entries)
        entries.append((len(remap), len(prims), len(cur_remap), len(cur_prims)))
        remap.extend(cur_remap)
        for la, lb, lc in cur_prims:
            prims.append(la | (lb << 7) | (lc << 14) | (mi << 21))
        cur_map.clear()
        cur_remap.clear()
        cur_prims.clear()

    for a, b, c in tris.tolist():
        added = (0 if a in cur_map else 1) + (0 if (b == a or b in cur_map) else 1) + (0 if (c == a or c == b or c in cur_map) else 1)
        if len(cur_prims) >= 126 or len(cur_remap) + added > 64:
            flush()
        loc = []
        for v in (a, b, c):
            if v not in cur_map:
                cur_map[v] = len(cur_remap)
                cur_remap.append(v)
            loc.append(cur_map[v])
        cur_prims.append((loc[0], loc[1], loc[2]))
    flush()

    mc, tp, tr = len(entries), len(prims), len(remap)
    out = bytearray(12 + mc * 16 + tp * 4 + tr * 2)
    struct.pack_into("<III", out, 0, 0x80000000 | mc, tp, tr)
    e_off = 12
    for mi, (vo, po, vc_m, pc_m) in enumerate(entries):
        packed = (vo & 0xFFFF) | ((po & 0xFFFF) << 16)
        struct.pack_into("<IHH", out, e_off + mi * 16 + 4, packed, vc_m, pc_m)
    p_off = e_off + mc * 16
    out[p_off : p_off + tp * 4] = np.asarray(prims, dtype="<u4").tobytes()
    r_off = p_off + tp * 4
    out[r_off : r_off + tr * 2] = np.asarray(remap, dtype="<u2").tobytes()
    _align(out, 16)
    return bytes(out)


def encode_world_drawable(drw: DecodedDrawable) -> Tuple[bytes, bytes]:
    """Encode a DecodedDrawable into authentic RAGE 9 World Drawable (d1, d2) buffers."""
    d1 = bytearray()
    d2 = bytearray()

    def alloc_d1(sz: int) -> int:
        _align(d1, 16)
        off = len(d1)
        d1.extend(b"\x00" * sz)
        return off

    drw_off = alloc_d1(0x90)
    max_sh = max((g.shader_index for g in drw.geometries), default=0)
    sh_cnt = max(max_sh + 1, (max(drw.shader_samplers.keys()) + 1) if drw.shader_samplers else 1)
    sg_off = alloc_d1(0x20)
    sh_arr = alloc_d1(sh_cnt * 8)

    for si in range(sh_cnt):
        sp = alloc_d1(0x40)
        eff_off = alloc_d1(0x10)
        struct.pack_into("<I", d1, eff_off, drw.shader_effects.get(si, 0x0701))
        sams = drw.shader_samplers.get(si, {})
        p10 = -1
        if sams:
            smax = min(16, max(sams.keys()) + 1)
            p10 = alloc_d1(smax * 8)
            for k, h64 in sams.items():
                if 0 <= k < smax:
                    pq = alloc_d1(0x50)
                    tp = alloc_d1(0x20)
                    struct.pack_into("<Q", d1, tp + 0x08, h64)
                    struct.pack_into("<Q", d1, pq + 0x30, VIRT_BASE + tp)
                    struct.pack_into("<Q", d1, p10 + k * 8, VIRT_BASE + pq)
        struct.pack_into("<Q", d1, sp + 0x10, VIRT_BASE + p10 if p10 >= 0 else 0)
        struct.pack_into("<Q", d1, sp + 0x20, VIRT_BASE + eff_off)
        d1[sp + 0x3B] = 1
        struct.pack_into("<Q", d1, sh_arr + si * 8, VIRT_BASE + sp)

    struct.pack_into("<QHH", d1, sg_off + 0x10, VIRT_BASE + sh_arr, sh_cnt, sh_cnt)

    lg_off = alloc_d1(64)
    for lod in range(4):
        lgeoms = [g for g in drw.geometries if g.lod_index == lod]
        if not lgeoms:
            continue
        m_arr = alloc_d1(8)
        mp = alloc_d1(0x30)
        ga = alloc_d1(len(lgeoms) * 8)
        sh_map = alloc_d1(len(lgeoms) * 2)
        for gi, g in enumerate(lgeoms):
            _align(d2, 16)
            qb_off = len(d2)
            d2.extend(encode_quantized_vertex_block(g))
            _align(d2, 16)
            mo_off = len(d2)
            d2.extend(encode_meshlets(g.triangles))

            gp = alloc_d1(0x50)
            vb = alloc_d1(0x20)
            p40 = alloc_d1(0x10)
            mh = alloc_d1(0x20)
            struct.pack_into("<Q", d1, vb + 0x18, PHYS_BASE + qb_off)
            struct.pack_into("<Q", d1, mh + 0x18, PHYS_BASE + mo_off)
            struct.pack_into("<Q", d1, p40, VIRT_BASE + mh)
            struct.pack_into("<Q", d1, gp + 0x08, VIRT_BASE + vb)
            struct.pack_into("<Q", d1, gp + 0x40, VIRT_BASE + p40)
            struct.pack_into("<Q", d1, ga + gi * 8, VIRT_BASE + gp)
            struct.pack_into("<H", d1, sh_map + gi * 2, g.shader_index)

        struct.pack_into("<QHH", d1, mp + 0x08, VIRT_BASE + ga, len(lgeoms), len(lgeoms))
        struct.pack_into("<Q", d1, mp + 0x20, VIRT_BASE + sh_map)
        struct.pack_into("<Q", d1, m_arr, VIRT_BASE + mp)
        struct.pack_into("<QHH", d1, lg_off + lod * 16, VIRT_BASE + m_arr, 1, 1)

    struct.pack_into("<Q", d1, drw_off + 0x10, VIRT_BASE + sg_off)
    struct.pack_into("<Q", d1, drw_off + 0x50, VIRT_BASE + lg_off)
    struct.pack_into("<4f", d1, drw_off + 0x70, *drw.lod_dists[:4])
    _align(d1, 16)
    _align(d2, 16)
    return bytes(d1), bytes(d2)
