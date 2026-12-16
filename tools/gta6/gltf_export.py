"""Self-contained glTF 2.0 (.glb) and Wavefront (.obj) exporters for DecodedDrawable."""

from __future__ import annotations

import json
import math
import struct
from typing import Any, Dict, List, Optional, Sequence

import numpy as np

from .drawable import DecodedDrawable, DecodedGeometry
from .rpf9 import EtpfEntry, TtpfIndex
from .shader import classify_shader_slots
from .skeleton import DecodedSkeleton
from .texture import extract_etpf_png_bytes


def _pad4(buf: bytearray, pad_byte: int = 0) -> None:
    rem = len(buf) & 3
    if rem:
        buf.extend(bytes([pad_byte]) * (4 - rem))


def _append_accessor(
    bin_buf: bytearray,
    buffer_views: List[Dict[str, Any]],
    accessors: List[Dict[str, Any]],
    arr: np.ndarray,
    component_type: int,
    acc_type: str,
    target: Optional[int] = None,
    normalized: bool = False,
    with_minmax: bool = False,
) -> int:
    _pad4(bin_buf)
    raw = np.ascontiguousarray(arr).tobytes()
    byte_offset = len(bin_buf)
    bin_buf.extend(raw)

    bv: Dict[str, Any] = {
        "buffer": 0,
        "byteOffset": byte_offset,
        "byteLength": len(raw),
    }
    if target is not None:
        bv["target"] = target
    bv_idx = len(buffer_views)
    buffer_views.append(bv)

    acc: Dict[str, Any] = {
        "bufferView": bv_idx,
        "componentType": component_type,
        "count": int(arr.shape[0]),
        "type": acc_type,
    }
    if normalized:
        acc["normalized"] = True
    if with_minmax:
        acc["min"] = [float(x) for x in arr.min(axis=0)]
        acc["max"] = [float(x) for x in arr.max(axis=0)]
    acc_idx = len(accessors)
    accessors.append(acc)
    return acc_idx


def _qmul(a: Sequence[float], b: Sequence[float]) -> List[float]:
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return [
        aw * bx + ax * bw + ay * bz - az * by,
        aw * by - ax * bz + ay * bw + az * bx,
        aw * bz + ax * by - ay * bx + az * bw,
        aw * bw - ax * bx - ay * by - az * bz,
    ]


def export_glb(
    drawables: Sequence[DecodedDrawable],
    out_path: str,
    yup: bool = True,
    skeleton: Optional[DecodedSkeleton] = None,
    embed_textures: Optional[TtpfIndex] = None,
    all_lods: bool = False,
) -> Dict[str, int]:
    """Write one or more DecodedDrawables to a binary glTF 2.0 (.glb) file.

    RAGE is Z-up; when yup=True (glTF spec default), converts (x, y, z) -> (x, z, -y)
    which preserves right-handed winding so Blender / three.js / viewers display upright.
    When `skeleton` (or an embedded drawable skeleton) is provided, emits full glTF 2.0
    `skins`, joint node hierarchy, inverseBindMatrices, and standard JOINTS_0/WEIGHTS_0.
    When `embed_textures` is provided, decodes BC1/BC4/BC5 PBR textures to embedded PNGs.
    """
    bin_buf = bytearray()
    buffer_views: List[Dict[str, Any]] = []
    accessors: List[Dict[str, Any]] = []
    meshes: List[Dict[str, Any]] = []
    nodes: List[Dict[str, Any]] = []
    materials: List[Dict[str, Any]] = []
    skins: List[Dict[str, Any]] = []
    images: List[Dict[str, Any]] = []
    textures: List[Dict[str, Any]] = []
    samplers_gltf: List[Dict[str, Any]] = []
    mat_map: Dict[str, int] = {}
    tex_cache: Dict[int, Optional[int]] = {}

    total_verts = 0
    total_tris = 0
    game_normal_meshes = 0
    skinned_meshes = 0

    def embed_etpf_tex(ent: Optional[EtpfEntry]) -> Optional[int]:
        if ent is None:
            return None
        if ent.hash64 in tex_cache:
            return tex_cache[ent.hash64]
        png_bytes, _, _ = extract_etpf_png_bytes(ent)
        if png_bytes is None:
            tex_cache[ent.hash64] = None
            return None
        _pad4(bin_buf)
        bo = len(bin_buf)
        bin_buf.extend(png_bytes)
        bv_idx = len(buffer_views)
        buffer_views.append({"buffer": 0, "byteOffset": bo, "byteLength": len(png_bytes)})
        img_idx = len(images)
        images.append({"bufferView": bv_idx, "mimeType": "image/png", "name": f"0x{ent.hash64:016x}"})
        if not samplers_gltf:
            samplers_gltf.append({"magFilter": 9729, "minFilter": 9987, "wrapS": 10497, "wrapT": 10497})
        t_idx = len(textures)
        textures.append({"sampler": 0, "source": img_idx})
        tex_cache[ent.hash64] = t_idx
        return t_idx

    if skeleton is None:
        for d in drawables:
            if d.skeleton is not None:
                skeleton = d.skeleton
                break

    # Emit glTF joint hierarchy + skin if skeleton is available
    skin_idx: Optional[int] = None
    skel_root_nodes: List[int] = []
    if skeleton is not None and len(skeleton.bones) > 0:
        # C maps RAGE Z-up col vec -> glTF Y-up col vec: (x, y, z) -> (x, z, -y) = RotX(-90 deg)
        # In RAGE row-vector notation, v_gltf_row = v_rage_row @ C_row where C_row = C^T:
        #   [1, 0,  0, 0]
        #   [0, 0, -1, 0]
        #   [0, 1,  0, 0]
        #   [0, 0,  0, 1]
        # Note: RAGE quat (x,y,z,w) acts on row vectors via v' = q^-1 v q? Actually in Rsc8/9 FK:
        #   M_row[:3,:3] = quat_to_mat(q) where row-vec * M_row = col-vec rotated by q^-1 (conjugate)!
        #   So glTF standard quaternion (which rotates col vectors by +q) is the CONJUGATE (-x, -y, -z, w)!
        c_row = np.array(
            [[1, 0, 0, 0], [0, 0, -1, 0], [0, 1, 0, 0], [0, 0, 0, 1]],
            dtype=np.float32,
        )
        c_row_inv = c_row.T  # orthogonal
        s_half = math.sqrt(0.5)
        q_c = (-s_half, 0.0, 0.0, s_half)  # RotX(-90 deg) for glTF col vectors

        children_by_parent: Dict[int, List[int]] = {}
        joint_node_base = len(nodes)
        joint_indices: List[int] = []

        for b in skeleton.bones:
            n_idx = len(nodes)
            joint_indices.append(n_idx)
            # RAGE quaternion (x,y,z,w) in row-vector FK has M_col = M_row^T = standard +q rotation
            q_gltf = [float(b.rotation[0]), float(b.rotation[1]), float(b.rotation[2]), float(b.rotation[3])]
            qlen = math.sqrt(sum(c * c for c in q_gltf)) or 1.0
            q_gltf = [c / qlen for c in q_gltf]
            t_gltf = [float(b.position[0]), float(b.position[1]), float(b.position[2])]
            s_gltf = [float(b.scale[0]), float(b.scale[1]), float(b.scale[2])]

            if b.parent_index < 0:
                if yup:
                    t_gltf = [t_gltf[0], t_gltf[2], -t_gltf[1]]
                    q_gltf = _qmul(q_c, q_gltf)
                skel_root_nodes.append(n_idx)
            else:
                children_by_parent.setdefault(b.parent_index, []).append(n_idx)

            nodes.append({
                "name": b.name,
                "translation": t_gltf,
                "rotation": q_gltf,
                "scale": s_gltf,
            })

        for p_bi, ch_nodes in children_by_parent.items():
            nodes[joint_node_base + p_bi]["children"] = ch_nodes

        # Inverse bind matrices: in row-vector convention, M_inv_gltf_row = C_row_inv @ M_inv_rage_row
        # Stored row-by-row = glTF column-major layout of (M_inv_gltf_row)^T!
        inv_mats = np.empty((len(skeleton.bones), 4, 4), dtype=np.float32)
        for i, b in enumerate(skeleton.bones):
            inv_mats[i] = (c_row_inv @ b.inv_bind_matrix) if yup else b.inv_bind_matrix
        ibm_acc = _append_accessor(
            bin_buf, buffer_views, accessors, inv_mats.reshape(len(skeleton.bones), 16), 5126, "MAT4"
        )
        skin_idx = len(skins)
        skins.append({
            "name": skeleton.name,
            "inverseBindMatrices": ibm_acc,
            "joints": joint_indices,
            "skeleton": skel_root_nodes[0] if skel_root_nodes else joint_indices[0],
        })

    def get_material(mat_name: str, effect_id: int = 0, extra_samplers: Optional[Dict[int, int]] = None) -> int:
        if mat_name in mat_map:
            return mat_map[mat_name]
        idx = len(materials)
        pbr: Dict[str, Any] = {
            "baseColorFactor": [1.0, 1.0, 1.0, 1.0] if embed_textures else [0.8, 0.8, 0.8, 1.0],
            "metallicFactor": 0.0,
            "roughnessFactor": 0.75,
        }
        mat: Dict[str, Any] = {"name": mat_name, "pbrMetallicRoughness": pbr}
        if embed_textures is not None and extra_samplers:
            slots = classify_shader_slots(effect_id, extra_samplers, embed_textures)
            alb_tex = embed_etpf_tex(slots.albedo)
            if alb_tex is not None:
                pbr["baseColorTexture"] = {"index": alb_tex}
            nrm_tex = embed_etpf_tex(slots.normal)
            if nrm_tex is not None:
                mat["normalTexture"] = {"index": nrm_tex}
        if extra_samplers:
            mat["extras"] = {
                "gta6_effect_id": f"0x{effect_id:08x}",
                "gta6_samplers": {str(k): f"0x{v:016x}" for k, v in sorted(extra_samplers.items())},
            }
        materials.append(mat)
        mat_map[mat_name] = idx
        return idx

    def to_gltf_vec3(v: np.ndarray) -> np.ndarray:
        if not yup:
            return v.astype(np.float32)
        out = np.empty_like(v, dtype=np.float32)
        out[:, 0] = v[:, 0]
        out[:, 1] = v[:, 2]
        out[:, 2] = -v[:, 1]
        return out

    for drw in drawables:
        child_nodes: List[int] = []
        for g in drw.geometries:
            if not all_lods and g.lod_index != 0:
                continue
            pos = to_gltf_vec3(g.positions)
            nrm = to_gltf_vec3(g.normals)
            idx_flat = g.triangles.reshape(-1)
            if int(idx_flat.max()) < 65536:
                idx_arr = idx_flat.astype(np.uint16)
                idx_ctype = 5123  # UNSIGNED_SHORT
            else:
                idx_arr = idx_flat.astype(np.uint32)
                idx_ctype = 5125  # UNSIGNED_INT

            attrs: Dict[str, int] = {
                "POSITION": _append_accessor(bin_buf, buffer_views, accessors, pos, 5126, "VEC3", 34962, with_minmax=True),
                "NORMAL": _append_accessor(bin_buf, buffer_views, accessors, nrm, 5126, "VEC3", 34962),
            }
            if g.tangents is not None:
                t4 = np.empty_like(g.tangents, dtype=np.float32)
                t4[:, :3] = to_gltf_vec3(g.tangents[:, :3])
                t4[:, 3] = g.tangents[:, 3]
                attrs["TANGENT"] = _append_accessor(bin_buf, buffer_views, accessors, t4, 5126, "VEC4", 34962)
            if g.uv0 is not None:
                # glTF UV origin is top-left (same as DirectX/RAGE); undo our OpenGL 1-v flip
                uv0 = g.uv0.copy()
                uv0[:, 1] = 1.0 - uv0[:, 1]
                attrs["TEXCOORD_0"] = _append_accessor(bin_buf, buffer_views, accessors, uv0, 5126, "VEC2", 34962)
            if g.uv1 is not None:
                uv1 = g.uv1.copy()
                uv1[:, 1] = 1.0 - uv1[:, 1]
                attrs["TEXCOORD_1"] = _append_accessor(bin_buf, buffer_views, accessors, uv1, 5126, "VEC2", 34962)
            if g.color0 is not None:
                attrs["COLOR_0"] = _append_accessor(bin_buf, buffer_views, accessors, g.color0, 5121, "VEC4", 34962, normalized=True)
            # Skin attributes: emit real glTF JOINTS_0/WEIGHTS_0 (+_1) when skeleton is present
            use_real_skin = False
            if g.joints0 is not None and g.weights0 is not None:
                if skeleton is not None and skin_idx is not None:
                    if g.bone_palette:
                        remap = skeleton.remap_palette(g.bone_palette)
                        j0 = remap[np.minimum(g.joints0, len(remap) - 1)]
                    else:
                        j0 = np.minimum(g.joints0, len(skeleton.bones) - 1).astype(np.uint16)
                    w0 = g.weights0.astype(np.float32)
                    if g.joints1 is not None and g.weights1 is not None:
                        if g.bone_palette:
                            j1 = remap[np.minimum(g.joints1, len(remap) - 1)]
                        else:
                            j1 = np.minimum(g.joints1, len(skeleton.bones) - 1).astype(np.uint16)
                        w1 = g.weights1.astype(np.float32)
                        wsum = np.maximum(1e-6, w0.sum(axis=1, keepdims=True) + w1.sum(axis=1, keepdims=True))
                        w0 /= wsum
                        w1 /= wsum
                        attrs["JOINTS_0"] = _append_accessor(bin_buf, buffer_views, accessors, j0, 5123, "VEC4", 34962)
                        attrs["WEIGHTS_0"] = _append_accessor(bin_buf, buffer_views, accessors, w0, 5126, "VEC4", 34962)
                        attrs["JOINTS_1"] = _append_accessor(bin_buf, buffer_views, accessors, j1, 5123, "VEC4", 34962)
                        attrs["WEIGHTS_1"] = _append_accessor(bin_buf, buffer_views, accessors, w1, 5126, "VEC4", 34962)
                    else:
                        wsum = np.maximum(1e-6, w0.sum(axis=1, keepdims=True))
                        w0 /= wsum
                        attrs["JOINTS_0"] = _append_accessor(bin_buf, buffer_views, accessors, j0, 5123, "VEC4", 34962)
                        attrs["WEIGHTS_0"] = _append_accessor(bin_buf, buffer_views, accessors, w0, 5126, "VEC4", 34962)
                    use_real_skin = True
                    skinned_meshes += 1
                else:
                    attrs["_GTA6_JOINTS_0"] = _append_accessor(bin_buf, buffer_views, accessors, g.joints0, 5123, "VEC4", 34962)
                    attrs["_GTA6_WEIGHTS_0"] = _append_accessor(bin_buf, buffer_views, accessors, g.weights0, 5121, "VEC4", 34962, normalized=True)
                    if g.joints1 is not None and g.weights1 is not None:
                        attrs["_GTA6_JOINTS_1"] = _append_accessor(bin_buf, buffer_views, accessors, g.joints1, 5123, "VEC4", 34962)
                        attrs["_GTA6_WEIGHTS_1"] = _append_accessor(bin_buf, buffer_views, accessors, g.weights1, 5121, "VEC4", 34962, normalized=True)

            idx_acc = _append_accessor(bin_buf, buffer_views, accessors, idx_arr, idx_ctype, "SCALAR", 34963)
            mat_name = f"{drw.name}_sh{g.shader_index:02d}"
            mat_idx = get_material(
                mat_name,
                drw.shader_effects.get(g.shader_index, 0),
                drw.shader_samplers.get(g.shader_index),
            )

            mesh_idx = len(meshes)
            meshes.append({
                "name": g.name,
                "primitives": [{
                    "attributes": attrs,
                    "indices": idx_acc,
                    "material": mat_idx,
                    "mode": 4,
                }],
                "extras": {
                    "minor_axis": g.minor_axis,
                    "render_bucket": g.render_bucket,
                    "normals_from_game": g.normals_from_game,
                },
            })
            node_idx = len(nodes)
            mesh_node: Dict[str, Any] = {"name": g.name, "mesh": mesh_idx}
            if use_real_skin and skin_idx is not None:
                mesh_node["skin"] = skin_idx
            nodes.append(mesh_node)
            child_nodes.append(node_idx)

            total_verts += len(pos)
            total_tris += len(g.triangles)
            if g.normals_from_game:
                game_normal_meshes += 1

        if child_nodes and len(drawables) > 1:
            parent_idx = len(nodes)
            nodes.append({"name": drw.name, "children": child_nodes})

    _pad4(bin_buf, 0)
    mesh_roots = (
        [i for i, n in enumerate(nodes) if "children" in n and i >= (len(skeleton.bones) if skeleton else 0)]
        if len(drawables) > 1
        else [i for i, n in enumerate(nodes) if "mesh" in n]
    )
    root_nodes = skel_root_nodes + mesh_roots

    gltf: Dict[str, Any] = {
        "asset": {"version": "2.0", "generator": "gta6-vanta-toolkit"},
        "scene": 0,
        "scenes": [{"name": "GTA6_Export", "nodes": root_nodes}],
        "nodes": nodes,
        "meshes": meshes,
        "materials": materials,
        "accessors": accessors,
        "bufferViews": buffer_views,
        "buffers": [{"byteLength": len(bin_buf)}],
    }
    if skins:
        gltf["skins"] = skins
    if images:
        gltf["images"] = images
        gltf["textures"] = textures
        gltf["samplers"] = samplers_gltf
    json_bytes = bytearray(json.dumps(gltf, separators=(",", ":")).encode("utf-8"))
    _pad4(json_bytes, 0x20)

    total_len = 12 + 8 + len(json_bytes) + 8 + len(bin_buf)
    with open(out_path, "wb") as f:
        f.write(struct.pack("<3I", 0x46546C67, 2, total_len))
        f.write(struct.pack("<2I", len(json_bytes), 0x4E4F534A))
        f.write(json_bytes)
        f.write(struct.pack("<2I", len(bin_buf), 0x004E4942))
        f.write(bin_buf)

    return {
        "meshes": len(meshes),
        "vertices": total_verts,
        "triangles": total_tris,
        "game_normal_meshes": game_normal_meshes,
        "skinned_meshes": skinned_meshes,
        "bones": len(skeleton.bones) if skeleton else 0,
        "embedded_textures": len(images),
        "bytes": total_len,
    }


def export_obj(drawables: Sequence[DecodedDrawable], out_path: str) -> Dict[str, int]:
    """Export one or more DecodedDrawables to Wavefront OBJ (with normals + UVs)."""
    v_off = vn_off = vt_off = 0
    total_verts = total_tris = 0
    with open(out_path, "w", encoding="utf-8") as f:
        f.write("# Exported by gta6-vanta-toolkit\n")
        for drw in drawables:
            for g in drw.geometries:
                f.write(f"o {g.name}\n")
                for x, y, z in g.positions:
                    f.write(f"v {x:.6f} {y:.6f} {z:.6f}\n")
                for nx, ny, nz in g.normals:
                    f.write(f"vn {nx:.6f} {ny:.6f} {nz:.6f}\n")
                has_uv = g.uv0 is not None
                if has_uv:
                    for u, v in g.uv0:
                        f.write(f"vt {u:.6f} {v:.6f}\n")
                f.write(f"usemtl {drw.name}_sh{g.shader_index:02d}\n")
                for a, b, c in g.triangles:
                    a1, b1, c1 = int(a) + 1, int(b) + 1, int(c) + 1
                    if has_uv:
                        f.write(f"f {v_off+a1}/{vt_off+a1}/{vn_off+a1} {v_off+b1}/{vt_off+b1}/{vn_off+b1} {v_off+c1}/{vt_off+c1}/{vn_off+c1}\n")
                    else:
                        f.write(f"f {v_off+a1}//{vn_off+a1} {v_off+b1}//{vn_off+b1} {v_off+c1}//{vn_off+c1}\n")
                vc = len(g.positions)
                v_off += vc
                vn_off += vc
                if has_uv:
                    vt_off += vc
                total_verts += vc
                total_tris += len(g.triangles)
    return {"vertices": total_verts, "triangles": total_tris}
