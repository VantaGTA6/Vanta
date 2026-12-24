# SPDX-License-Identifier: GPL-3.0-or-later
"""Importar GTA6 do Vanta: Blender add-on for the files Vanta's "Exportar para Blender" writes.

- <name>.glb from Vanta (object: mesh + armature + PNG textures, material slots in extras)
- <model>.glb + <model>.hair.glb from the ped export (strand hair)

File > Import > GTA6 do Vanta (.glb). Imports the glTF with Blender's own importer, then
1. builds the material node trees from the glTF material extras (every texture slot as an image
   node with its role; base colour, normal and emissive wired, the rest framed and left unwired
   because their channel layout is not verified),
2. turns <stem>.hair.glb next to the file into hair curves parented to the armature's head bone,
   with the head mesh as surface.

Scene round-trip with the Vanta World Editor (Mapa > Blender):
- File > Import > Cena do Vanta (.vanta-blender.json): one object per placement, relative to the file's origin,
  with the placement metadata in custom properties (vanta_key, vanta_model, vanta_name). The models Vanta wrote next to
  the scene ("models" in the file, or a folder of <name>.glb) are shown; a proxy cube stands in for the rest.
- Move, rotate, scale, duplicate (Shift+D) or delete objects; add new ones with "Novo placement do Vanta".
- File > Export > Cena do Vanta (.vanta-blender.json) writes the result back; Vanta shows a diff before applying it.

Also runs headless, for tests:
    blender -b --factory-startup --python __init__.py -- <file.glb> [--no-hair] [--save out.blend] [--report out.json] [--render out.png]
    blender -b --factory-startup --python __init__.py -- <scene.vanta-blender.json> [--models dir] [--export-scene out.vanta-blender.json] [--save out.blend]
"""

bl_info = {
    "name": "Importar GTA6 do Vanta",
    "author": "Vanta GTA6 integration",
    "version": (1, 2, 0),
    "blender": (4, 2, 0),
    "location": "File > Import/Export > GTA6 do Vanta / Cena do Vanta; 3D View > Sidebar > Vanta",
    "description": "Import GTA VI models exported by Vanta (objects) or by the Vanta ped export, with materials and strand hair; round-trip World Editor scenes",
    "category": "Import-Export",
}

import json
import os
import struct
import sys

import bpy
from bpy.props import BoolProperty, StringProperty
from bpy_extras.io_utils import ExportHelper, ImportHelper
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform


# --------------------------------------------------------------------------- glb reading

def read_glb(path):
    with open(path, "rb") as f:
        data = f.read()
    if data[:4] != b"glTF":
        raise ValueError(f"{path}: not a GLB")
    jlen = struct.unpack_from("<I", data, 12)[0]
    doc = json.loads(data[20:20 + jlen])
    bin_at = 20 + jlen
    if bin_at + 8 <= len(data):
        blen = struct.unpack_from("<I", data, bin_at)[0]
        return doc, data[bin_at + 8:bin_at + 8 + blen]
    return doc, b""


def accessor(doc, buf, i):
    a = doc["accessors"][i]
    v = doc["bufferViews"][a["bufferView"]]
    width = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
    fmt = {5126: "f", 5125: "I", 5123: "H", 5121: "B"}[a["componentType"]]
    off = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    n = a["count"] * width
    return struct.unpack_from(f"<{n}{fmt}", buf, off), width


# --------------------------------------------------------------------------- materials

ROLE_ORDER = ("Albedo", "Normal", "Specular", "Roughness", "Sss", "Emissive", "TintPalette", "Dirt", "MaterialPack", "Mask", "Height", "Other", "Unknown")


def material_slots(mat_json, glb_dir, glb_stem):
    """[(role, param, image path or None)] for one glTF material, Vanta extras (object or ped export layout)."""
    ex = mat_json.get("extras") or {}
    out = []
    if isinstance(ex.get("slots"), list):  # Vanta
        folder = os.path.join(glb_dir, glb_stem + "_tex")
        for s in ex["slots"]:
            # a single model has its own folder; the models of a scene share one
            cands = [os.path.join(d, f"{s.get('hash')}.png") for d in (folder, os.path.join(glb_dir, "textures"))]
            out.append((s.get("role") or "Unknown", s.get("param") or f"slot{s.get('slot')}", next((p for p in cands if os.path.isfile(p)), None)))
    elif isinstance(ex.get("textures"), list):  # ped export layout
        for t in ex["textures"]:
            role = {"base_color": "Albedo", "normal": "Normal"}.get(t.get("role_guess"), None)
            param = t.get("param_name") or f"0x{t.get('param_hash', '?')}"
            if role is None:
                pl = param.lower()
                role = ("Albedo" if "diffuse" in pl else "Normal" if ("bump" in pl or "normal" in pl) else
                        "TintPalette" if "tintpalette" in pl else "Specular" if "spec" in pl else
                        "Emissive" if "emissive" in pl else "Unknown")
            out.append((role, param, find_png(t, glb_dir)))
    return out


def find_png(t, glb_dir):
    h = t.get("hash64")
    cands = []
    if t.get("png"):
        cands += [os.path.join(glb_dir, t["png"]), os.path.join(glb_dir, "textures", os.path.basename(t["png"]))]
    if h:
        cands += [os.path.join(glb_dir, "textures", f"{h}.png"), os.path.join(glb_dir, "textures", "ttpf", f"{h}.png")]
    for c in cands:
        if os.path.isfile(c):
            return os.path.normpath(c)
    if h:
        for root, _, files in os.walk(os.path.join(glb_dir, "textures")):
            if f"{h}.png" in files:
                return os.path.join(root, f"{h}.png")
    return None


def load_image(path, non_color):
    name = os.path.basename(path)
    img = bpy.data.images.get(name)
    if img is None or os.path.normpath(bpy.path.abspath(img.filepath)) != os.path.normpath(path):
        img = bpy.data.images.load(path, check_existing=True)
    if non_color:
        try:
            img.colorspace_settings.name = "Non-Color"
        except TypeError:
            pass
    return img


def principled(nt):
    return next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)


def linked(sock):
    return sock is not None and sock.is_linked


def is_placeholder(size):
    """The game fills unused slots with a flat 4x4 picture; as emission a white one would make a whole wall glow."""
    return max(size) <= 8


def build_material(mat, slots):
    """Image node per slot; wire base colour / normal / emissive where the glTF importer did not."""
    nt = mat.node_tree
    bsdf = principled(nt) if nt is not None else None
    if bsdf is None:
        return 0
    frame = nt.nodes.new("NodeFrame")
    frame.label = "GTA6 texture slots"
    made = 0
    y = 300
    existing = {n.image.filepath and os.path.normpath(bpy.path.abspath(n.image.filepath))
                for n in nt.nodes if n.type == "TEX_IMAGE" and n.image}
    for role, param, path in sorted(slots, key=lambda s: ROLE_ORDER.index(s[0]) if s[0] in ROLE_ORDER else 99):
        if path is None:
            continue
        mat[f"gta6_{role.lower()}_{param}"] = os.path.basename(path)
        if os.path.normpath(path) in existing:
            continue  # the glTF importer already made this one (base colour / normal)
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = load_image(path, non_color=role not in ("Albedo", "Emissive", "TintPalette"))
        tex.label = f"{role}: {param}"
        tex.location = (bsdf.location.x - 900, bsdf.location.y + y)
        tex.parent = frame
        y -= 280
        made += 1
        if role == "Albedo" and not linked(bsdf.inputs.get("Base Color")):
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        elif role == "Normal" and not linked(bsdf.inputs.get("Normal")):
            nm = nt.nodes.new("ShaderNodeNormalMap")
            nm.location = (bsdf.location.x - 300, bsdf.location.y - 400)
            nt.links.new(tex.outputs["Color"], nm.inputs["Color"])
            nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
        elif role == "Emissive" and not is_placeholder(tex.image.size):
            sock = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
            if sock is not None and not linked(sock):
                nt.links.new(tex.outputs["Color"], sock)
                if "Emission Strength" in bsdf.inputs:
                    bsdf.inputs["Emission Strength"].default_value = 1.0
    return made


def apply_materials(doc, glb_path, new_mats):
    glb_dir = os.path.dirname(os.path.abspath(glb_path))
    stem = os.path.splitext(os.path.basename(glb_path))[0]
    by_name = {}
    for m in new_mats:
        base = m.name.rsplit(".", 1)[0] if m.name[-4:-3] == "." and m.name[-3:].isdigit() else m.name
        by_name.setdefault(base, []).append(m)
    stats = {"materials": 0, "image_nodes": 0, "slots": 0, "slots_missing_png": 0}
    for mj in doc.get("materials", []):
        slots = material_slots(mj, glb_dir, stem)
        stats["slots"] += len(slots)
        stats["slots_missing_png"] += sum(1 for s in slots if s[2] is None)
        for m in by_name.get(mj.get("name"), []):
            stats["image_nodes"] += build_material(m, slots)
            stats["materials"] += 1
    return stats


# --------------------------------------------------------------------------- hair

def add_attr(curves, name, kind, domain, values):
    at = curves.attributes.get(name) or curves.attributes.new(name, kind, domain)
    field = {"FLOAT": "value", "INT": "value", "FLOAT2": "vector"}[kind]
    at.data.foreach_set(field, values)


def hair_material():
    m = bpy.data.materials.get("strand_hair")
    if m is None:
        m = bpy.data.materials.new("strand_hair")
        if m.node_tree is None:  # Blender < 5: node trees are opt-in
            m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfHairPrincipled")
        bsdf.parametrization = "MELANIN"
        # dark brown: the export carries no hair colour. Blender 5.x renamed "Redness" to
        # "Melanin Redness", so set only the inputs present.
        for name, value in (("Melanin", 0.9), ("Melanin Redness", 0.3), ("Redness", 0.3), ("Roughness", 0.35)):
            if name in bsdf.inputs:
                bsdf.inputs[name].default_value = value
        nt.links.new(bsdf.outputs[0], out.inputs[0])
    return m


def build_hair(path):
    doc, buf = read_glb(path)
    made = []
    for mesh in doc["meshes"]:
        ex = mesh.get("extras", {})
        k = ex.get("points_per_strand")
        prim = mesh["primitives"][0]
        attrs = prim["attributes"]
        if not k or "POSITION" not in attrs:
            continue
        pos, _ = accessor(doc, buf, attrs["POSITION"])
        n = len(pos) // 3 // k
        if n == 0:
            continue
        cv = bpy.data.hair_curves.new(mesh["name"])
        cv.add_curves([k] * n)
        flat = [0.0] * (n * k * 3)
        for i in range(n * k):  # glTF Y-up -> Blender Z-up: (x, y, z) -> (x, -z, y)
            x, y, z = pos[3 * i:3 * i + 3]
            flat[3 * i:3 * i + 3] = (x, -z, y)
        cv.attributes["position"].data.foreach_set("vector", flat)
        if "_WIDTH" in attrs:
            w, _ = accessor(doc, buf, attrs["_WIDTH"])
            add_attr(cv, "radius", "FLOAT", "POINT", [x * 0.5 for x in w])
        if "TEXCOORD_0" in attrs:
            uv, _ = accessor(doc, buf, attrs["TEXCOORD_0"])
            root = []
            for s in range(n):
                root += (uv[2 * s * k], 1.0 - uv[2 * s * k + 1])
            add_attr(cv, "root_uv", "FLOAT2", "CURVE", root)
        for key, name in (("_CLUMP", "clump"), ("_VARIANT", "variant")):
            if key in attrs:
                vals, _ = accessor(doc, buf, attrs[key])
                add_attr(cv, name, "INT", "CURVE", [int(vals[s * k]) for s in range(n)])
        ob = bpy.data.objects.new(mesh["name"], cv)
        for key in ("slot", "placeholder", "groom", "grown", "share"):
            if key in ex:
                ob[key] = ex[key] if not isinstance(ex[key], (list, dict)) else json.dumps(ex[key])
        cv.materials.append(hair_material())
        made.append((ob, ex))
    return made


def head_mesh(objs):
    best = None
    for ob in objs:
        if ob.type == "MESH" and ("_head_" in ob.name or ob.name.startswith("head_")) and "eyes" not in ob.name:
            if best is None or len(ob.data.vertices) > len(best.data.vertices):
                best = ob
    return best


def surface_uvs(ob, head):
    me = head.data
    me.calc_loop_triangles()
    mw = head.matrix_world
    tris = me.loop_triangles
    bvh = BVHTree.FromPolygons([mw @ v.co for v in me.vertices], [t.vertices[:] for t in tris])
    uvl = me.uv_layers[0].data
    pos = ob.data.attributes["position"].data
    out = []
    for c in ob.data.curves:
        loc, _, idx, _ = bvh.find_nearest(ob.matrix_world @ pos[c.first_point_index].vector)
        if idx is None:
            out += (0.0, 0.0)
            continue
        t = tris[idx]
        vs = [mw @ me.vertices[v].co for v in t.vertices]
        us = [Vector((uvl[lp].uv.x, uvl[lp].uv.y, 0.0)) for lp in t.loops]
        uv = barycentric_transform(loc, *vs, *us)
        out += (uv.x, uv.y)
    return out


def import_hair(path, imported):
    made = build_hair(path)
    scene = bpy.context.scene
    coll = bpy.data.collections.new("hair")
    guides = bpy.data.collections.new("hair guides")
    scene.collection.children.link(coll)
    scene.collection.children.link(guides)
    for ob, ex in made:
        (guides if ex.get("guides") else coll).objects.link(ob)
        ob.hide_render = ob.hide_viewport = bool(ex.get("guides"))
    arm = next((o for o in imported if o.type == "ARMATURE"), None)
    head = head_mesh(imported)
    for ob, ex in made:
        world = ob.matrix_world.copy()
        if arm is not None:
            named = [b for b in ex.get("bones", []) if b in arm.data.bones]
            bone = next((b for b in named if b.lower().endswith("_head")), named[0] if named else None)
            ob.parent = arm
            if bone:
                ob.parent_type = "BONE"
                ob.parent_bone = bone
            ob.matrix_world = world
        if head is not None and head.data.uv_layers:
            ob.data.surface = head
            ob.data.surface_uv_map = head.data.uv_layers[0].name
            add_attr(ob.data, "surface_uv_coordinate", "FLOAT2", "CURVE", surface_uvs(ob, head))
    return {
        "hair_objects": len(made),
        "strands": sum(len(ob.data.curves) for ob, ex in made if not ex.get("guides")),
        "guide_strands": sum(len(ob.data.curves) for ob, ex in made if ex.get("guides")),
    }


# --------------------------------------------------------------------------- import

def hair_path_for(glb_path):
    stem, _ = os.path.splitext(glb_path)
    p = stem + ".hair.glb"
    return p if os.path.isfile(p) else None


def import_vanta_glb(path, with_hair=True, with_materials=True):
    """Import one Vanta/ped .glb (and its .hair.glb). Returns a report dict."""
    if path.lower().endswith(".hair.glb"):
        raise ValueError("Escolha o .glb do modelo; o .hair.glb ao lado entra junto.")
    before_obj = set(bpy.data.objects)
    before_mat = set(bpy.data.materials)
    bpy.ops.import_scene.gltf(filepath=path)
    imported = [o for o in bpy.data.objects if o not in before_obj and o.users_collection]
    # the glTF importer adds a bone-display mesh (custom shape of the bones): not part of the model
    shapes = {pb.custom_shape for o in imported if o.type == "ARMATURE" for pb in o.pose.bones if pb.custom_shape}
    imported = [o for o in imported if o not in shapes]
    new_mats = [m for m in bpy.data.materials if m not in before_mat]
    doc, _ = read_glb(path)
    report = {
        "file": path,
        "objects": len(imported),
        "meshes": sum(1 for o in imported if o.type == "MESH"),
        "armatures": sum(1 for o in imported if o.type == "ARMATURE"),
        "bones": sum(len(o.data.bones) for o in imported if o.type == "ARMATURE"),
        "skinned_meshes": sum(1 for o in imported if o.type == "MESH" and any(m.type == "ARMATURE" for m in o.modifiers)),
        "vertices": sum(len(o.data.vertices) for o in imported if o.type == "MESH"),
    }
    if with_materials:
        report.update(apply_materials(doc, path, new_mats))
    hp = hair_path_for(path) if with_hair else None
    if hp:
        report["hair_file"] = hp
        report.update(import_hair(hp, imported))
    return report


class IMPORT_SCENE_OT_vanta_gta6(bpy.types.Operator, ImportHelper):
    """Importar um .glb do GTA6 exportado pelo Vanta (objeto ou ped), com materiais e cabelo"""
    bl_idname = "import_scene.vanta_gta6"
    bl_label = "Importar GTA6 do Vanta"
    bl_options = {"REGISTER", "UNDO"}

    filename_ext = ".glb"
    filter_glob: StringProperty(default="*.glb", options={"HIDDEN"})
    import_hair: BoolProperty(name="Cabelo (.hair.glb)", description="Criar hair curves do .hair.glb ao lado do arquivo", default=True)
    build_materials: BoolProperty(name="Materiais do jogo", description="Montar os nós com todos os slots de textura", default=True)

    def execute(self, context):
        try:
            r = import_vanta_glb(self.filepath, self.import_hair, self.build_materials)
        except Exception as ex:  # noqa: BLE001 - report to the user
            self.report({"ERROR"}, str(ex))
            return {"CANCELLED"}
        msg = f"{r['meshes']} malhas, {r['bones']} ossos"
        if "strands" in r:
            msg += f", {r['strands']} fios de cabelo"
        self.report({"INFO"}, msg)
        return {"FINISHED"}


# --------------------------------------------------------------------------- scene round-trip (pure helpers)
#
# File format: Vanta's MapBlenderScene (*.vanta-blender.json). World coordinates as the game uses them
# (Z-up, right-handed, metres, the same axes as Blender), rotations as [x, y, z, w]. Objects are placed relative
# to "origin" so the scene sits near Blender's world centre; export adds the origin back. "scope" lists the keys
# that were exported: a scope key with no object in the result means "deleted in Blender".

SCENE_FORMAT = "vanta-blender-scene"
SCENE_VERSION = 1
SCENE_MAX_PLACEMENTS = 20000
SCENE_MAX_BYTES = 32 * 1024 * 1024
SCENE_META = "vanta_scene"


def read_scene_doc(path):
    """The validated scene document (a dict). Raises ValueError for anything that is not a Vanta scene."""
    if os.path.getsize(path) > SCENE_MAX_BYTES:
        raise ValueError(f"{os.path.basename(path)}: maior que {SCENE_MAX_BYTES // (1024 * 1024)} MiB")
    with open(path, "r", encoding="utf-8") as f:
        doc = json.load(f)
    if not isinstance(doc, dict) or doc.get("format") != SCENE_FORMAT:
        raise ValueError(f"{os.path.basename(path)}: não é uma cena do Vanta ({SCENE_FORMAT})")
    version = doc.get("version")
    if not isinstance(version, int) or version < 1 or version > SCENE_VERSION:
        raise ValueError(f"versão de cena não suportada: {version!r}")
    scope, placements = doc.get("scope"), doc.get("placements")
    if not isinstance(scope, list) or not isinstance(placements, list):
        raise ValueError("a cena precisa de 'scope' e 'placements'")
    if len(scope) > SCENE_MAX_PLACEMENTS or len(placements) > SCENE_MAX_PLACEMENTS:
        raise ValueError(f"mais de {SCENE_MAX_PLACEMENTS} placements")
    return doc


def _floats(value, count):
    if not isinstance(value, (list, tuple)) or len(value) != count:
        return None
    try:
        out = tuple(float(v) for v in value)
    except (TypeError, ValueError):
        return None
    return out if all(v == v and abs(v) != float("inf") for v in out) else None


def placement_to_local(p, origin):
    """(location, rotation (w, x, y, z), scale) of one placement relative to origin, or None when malformed."""
    pos, rot, sca = _floats(p.get("position"), 3), _floats(p.get("rotation"), 4), _floats(p.get("scale"), 3)
    if pos is None or rot is None or sca is None or not isinstance(p.get("modelId"), str):
        return None
    x, y, z, w = rot
    return (tuple(a - b for a, b in zip(pos, origin)), (w, x, y, z), sca)


def local_to_placement(key, model_id, name, location, rotation_wxyz, scale, origin):
    """The placement dict Vanta reads back. Rotation goes from Blender's (w, x, y, z) to [x, y, z, w]."""
    w, x, y, z = rotation_wxyz
    return {
        "key": key or None,
        "modelId": model_id,
        "name": name,
        "position": [float(a + b) for a, b in zip(location, origin)],
        "rotation": [float(x), float(y), float(z), float(w)],
        "scale": [float(v) for v in scale],
    }


def resolve_keys(records):
    """records: [{"key", "object", "recorded"}] (current object name, object name recorded at import).
    Blender copies custom properties on Shift+D: a copy carries the key of its source. The object whose name
    still matches the recorded one keeps the key; other holders become new placements (key None). When no
    holder matches (the original was renamed) all keep it and Vanta keeps the closest one."""
    holders = {}
    for r in records:
        if r.get("key"):
            holders.setdefault(r["key"], []).append(r)
    out = []
    for r in records:
        key = r.get("key")
        if key and len(holders[key]) > 1 and r.get("recorded") != r["object"] \
                and any(h.get("recorded") == h["object"] for h in holders[key]):
            key = None
        out.append(key)
    return out


def build_scene_doc(meta, placements):
    return {
        "format": SCENE_FORMAT,
        "version": SCENE_VERSION,
        "generator": "Blender add-on Importar GTA6 do Vanta",
        "project": meta.get("project"),
        "units": "meters",
        "upAxis": "Z",
        "origin": list(meta.get("origin", [0.0, 0.0, 0.0])),
        "scope": list(meta.get("scope", [])),
        "placements": placements,
    }


def scene_model_files(doc, scene_dir):
    """{model id: .glb path} of the models Vanta wrote with the scene. Only files inside the scene's own folder count."""
    models = doc.get("models")
    if not isinstance(models, dict):
        return {}
    root = os.path.realpath(scene_dir)
    out = {}
    for model_id, rel in models.items():
        if not isinstance(rel, str) or not rel.lower().endswith(".glb"):
            continue
        path = os.path.realpath(os.path.join(root, rel))
        try:
            inside = os.path.commonpath([root, path]) == root
        except ValueError:  # another drive
            inside = False
        if inside and os.path.isfile(path):
            out[model_id] = path
    return out


def safe_file_stem(name):
    return "".join(c if c.isalnum() or c in "._-" else "_" for c in name)[:120] or "modelo"


# --------------------------------------------------------------------------- scene round-trip (Blender)

def _scene_collections():
    return [c for c in bpy.data.collections if SCENE_META in c.keys()]


def _proxy_template(model_id, name, models_dir, cache, files, failed):
    """A collection holding the model's GLB (imported once): the scene's own file, or <name>.glb in models_dir; else None."""
    if model_id in cache:
        return cache[model_id]
    found = None
    for stem in (name, safe_file_stem(name or ""), safe_file_stem(model_id)) if models_dir else ():
        if stem and os.path.isfile(os.path.join(models_dir, stem + ".glb")):
            found = os.path.join(models_dir, stem + ".glb")
            break
    found = found or files.get(model_id)
    coll = None
    if found:
        before = set(bpy.data.objects)
        try:
            import_vanta_glb(found, with_hair=False)
        except Exception as ex:  # noqa: BLE001 - this model stays a cube, the scene still opens
            print(f"vanta_gta6: {found}: {ex}")
            failed.append(model_id)
            for o in [o for o in bpy.data.objects if o not in before]:
                bpy.data.objects.remove(o, do_unlink=True)
            cache[model_id] = None
            return None
        imported = [o for o in bpy.data.objects if o not in before]
        coll = bpy.data.collections.new(f"vanta_model {name or model_id}")
        for o in imported:
            for c in list(o.users_collection):
                c.objects.unlink(o)
            coll.objects.link(o)
    cache[model_id] = coll
    return coll


def import_vanta_scene(path, models_dir=None):
    doc = read_scene_doc(path)
    origin = _floats(doc.get("origin"), 3) or (0.0, 0.0, 0.0)
    stem = os.path.basename(path)
    for suffix in (".vanta-blender.json", ".json"):
        if stem.lower().endswith(suffix):
            stem = stem[: -len(suffix)]
            break
    root = bpy.data.collections.new(f"Vanta {stem}")
    bpy.context.scene.collection.children.link(root)
    root[SCENE_META] = json.dumps({
        "source": os.path.basename(path), "project": doc.get("project"),
        "origin": list(origin), "scope": doc["scope"],
    })
    templates = bpy.data.collections.get("Vanta modelos")
    cache, failed, created, skipped = {}, [], 0, 0
    files = scene_model_files(doc, os.path.dirname(os.path.abspath(path)))
    for p in doc["placements"]:
        if not isinstance(p, dict):
            skipped += 1
            continue
        local = placement_to_local(p, origin)
        if local is None:
            skipped += 1
            continue
        model_id = p["modelId"]
        name = p.get("name") if isinstance(p.get("name"), str) else model_id
        template = _proxy_template(model_id, name, models_dir, cache, files, failed)
        obj = bpy.data.objects.new(name, None)
        if template is not None:
            if templates is None:
                templates = bpy.data.collections.new("Vanta modelos")
                bpy.context.scene.collection.children.link(templates)
                bpy.context.view_layer.layer_collection.children[templates.name].exclude = True
            if template.name not in templates.children:
                templates.children.link(template)
            obj.instance_type = "COLLECTION"
            obj.instance_collection = template
        else:
            obj.empty_display_type = "CUBE"
            obj.empty_display_size = 0.5
        obj.location, (w, x, y, z), obj.scale = local[0], local[1], local[2]
        obj.rotation_mode = "QUATERNION"
        obj.rotation_quaternion = (w, x, y, z)
        root.objects.link(obj)
        if isinstance(p.get("key"), str) and p["key"]:
            obj["vanta_key"] = p["key"]
        obj["vanta_model"] = model_id
        obj["vanta_name"] = name
        obj["vanta_object"] = obj.name
        created += 1
    return {"collection": root.name, "objects": created, "skipped": skipped, "origin": list(origin),
            "models": sum(1 for c in cache.values() if c is not None), "failed": len(failed)}


def _scene_collection_for(context):
    colls = _scene_collections()
    if not colls:
        raise ValueError("Nenhuma cena do Vanta neste arquivo. Use File > Import > Cena do Vanta primeiro.")
    if len(colls) == 1:
        return colls[0]
    active = context.active_object if context else None
    for c in colls:
        if active is not None and active.name in c.all_objects:
            return c
    raise ValueError("Há mais de uma cena do Vanta: selecione um objeto da cena a exportar.")


def export_vanta_scene(path, collection):
    meta = json.loads(collection[SCENE_META])
    origin = _floats(meta.get("origin"), 3) or (0.0, 0.0, 0.0)
    objs = [o for o in collection.all_objects if isinstance(o.get("vanta_model"), str)]
    ignored = sum(1 for o in collection.all_objects if not isinstance(o.get("vanta_model"), str)
                  and o.parent is None)
    if len(objs) > SCENE_MAX_PLACEMENTS:
        raise ValueError(f"mais de {SCENE_MAX_PLACEMENTS} placements")
    keys = resolve_keys([{"key": o.get("vanta_key"), "object": o.name, "recorded": o.get("vanta_object")} for o in objs])
    placements = []
    for o, key in zip(objs, keys):
        loc, rot, sca = o.matrix_world.decompose()
        name = o.get("vanta_name") if isinstance(o.get("vanta_name"), str) else o.name
        if key is None and o.get("vanta_key"):
            name = o.name  # a duplicate: its own Blender name tells it apart in Vanta's diff
        placements.append(local_to_placement(key, o["vanta_model"], name, tuple(loc), tuple(rot), tuple(sca), origin))
    doc = build_scene_doc(meta, placements)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(doc, f, indent=1)
    return {"objects": len(placements), "ignored": ignored, "deleted": len(set(meta.get("scope", [])) - set(k for k in keys if k))}


class IMPORT_SCENE_OT_vanta_scene(bpy.types.Operator, ImportHelper):
    """Importar uma cena exportada pelo editor de mapa do Vanta (Mapa > Blender)"""
    bl_idname = "import_scene.vanta_scene"
    bl_label = "Importar cena do Vanta"
    bl_options = {"REGISTER", "UNDO"}

    filename_ext = ".json"
    filter_glob: StringProperty(default="*.vanta-blender.json", options={"HIDDEN"})
    models_dir: StringProperty(name="Pasta de modelos (.glb)", subtype="DIR_PATH",
                               description="Opcional: pasta com <nome>.glb seus, usada antes dos modelos que o Vanta exportou com a cena")

    def execute(self, context):
        try:
            r = import_vanta_scene(self.filepath, bpy.path.abspath(self.models_dir) if self.models_dir else None)
        except Exception as ex:  # noqa: BLE001 - report to the user
            self.report({"ERROR"}, str(ex))
            return {"CANCELLED"}
        self.report({"INFO"}, f"{r['objects']} objetos e {r['models']} modelos em '{r['collection']}'"
                    + (f", {r['skipped']} ignorados" if r["skipped"] else "")
                    + (f", {r['failed']} modelos não abriram" if r["failed"] else ""))
        return {"FINISHED"}


class EXPORT_SCENE_OT_vanta_scene(bpy.types.Operator, ExportHelper):
    """Exportar a cena editada de volta para o Vanta (Mapa > Blender > Importar alterações do Blender)"""
    bl_idname = "export_scene.vanta_scene"
    bl_label = "Exportar cena do Vanta"

    filename_ext = ".json"
    filter_glob: StringProperty(default="*.vanta-blender.json", options={"HIDDEN"})

    def invoke(self, context, event):
        try:
            meta = json.loads(_scene_collection_for(context)[SCENE_META])
            self.filepath = meta.get("source") or "cena.vanta-blender.json"
        except Exception:  # noqa: BLE001 - fall back to the default name
            pass
        return ExportHelper.invoke(self, context, event)

    def execute(self, context):
        path = self.filepath
        if not path.lower().endswith(".vanta-blender.json"):
            path = path[:-5] if path.lower().endswith(".json") else path
            path += ".vanta-blender.json"
        try:
            r = export_vanta_scene(path, _scene_collection_for(context))
        except Exception as ex:  # noqa: BLE001 - report to the user
            self.report({"ERROR"}, str(ex))
            return {"CANCELLED"}
        msg = f"{r['objects']} objetos exportados, {r['deleted']} excluídos"
        if r["ignored"]:
            msg += f"; {r['ignored']} objetos sem vanta_model ignorados"
        self.report({"INFO"}, msg)
        return {"FINISHED"}


class OBJECT_OT_vanta_add_placement(bpy.types.Operator):
    """Novo placement do Vanta no cursor 3D (vira um objeto novo no projeto ao importar de volta)"""
    bl_idname = "object.vanta_add_placement"
    bl_label = "Novo placement do Vanta"
    bl_options = {"REGISTER", "UNDO"}

    model_id: StringProperty(name="ID do modelo", description="archive.rpf@hex, como no Vanta (Adicionar objeto / Onde está)")
    name: StringProperty(name="Nome", default="")

    def invoke(self, context, event):
        active = context.active_object
        if active is not None and isinstance(active.get("vanta_model"), str) and not self.model_id:
            self.model_id = active["vanta_model"]
            self.name = active.get("vanta_name", "")
        return context.window_manager.invoke_props_dialog(self)

    def execute(self, context):
        if "@" not in self.model_id or ".rpf" not in self.model_id.lower():
            self.report({"ERROR"}, "ID do modelo inválido (esperado archive.rpf@hex)")
            return {"CANCELLED"}
        try:
            coll = _scene_collection_for(context)
        except ValueError as ex:
            self.report({"ERROR"}, str(ex))
            return {"CANCELLED"}
        name = self.name or self.model_id
        obj = bpy.data.objects.new(name, None)
        obj.empty_display_type = "CUBE"
        obj.empty_display_size = 0.5
        obj.location = context.scene.cursor.location
        obj.rotation_mode = "QUATERNION"
        coll.objects.link(obj)
        obj["vanta_model"] = self.model_id
        obj["vanta_name"] = name
        for o in context.selected_objects:
            o.select_set(False)
        obj.select_set(True)
        context.view_layer.objects.active = obj
        return {"FINISHED"}


class VIEW3D_PT_vanta_scene(bpy.types.Panel):
    bl_label = "Cena do Vanta"
    bl_space_type = "VIEW_3D"
    bl_region_type = "UI"
    bl_category = "Vanta"

    def draw(self, context):
        layout = self.layout
        layout.operator(IMPORT_SCENE_OT_vanta_scene.bl_idname, text="Importar cena…", icon="IMPORT")
        layout.operator(EXPORT_SCENE_OT_vanta_scene.bl_idname, text="Exportar para o Vanta…", icon="EXPORT")
        layout.operator(OBJECT_OT_vanta_add_placement.bl_idname, icon="ADD")
        obj = context.active_object
        if obj is not None and "vanta_model" in obj.keys():
            box = layout.box()
            box.label(text=obj.get("vanta_name", obj.name))
            box.prop(obj, '["vanta_model"]', text="Modelo")
            box.label(text=f"Chave: {obj.get('vanta_key', '(novo)')}")


def menu_import(self, context):
    self.layout.operator(IMPORT_SCENE_OT_vanta_gta6.bl_idname, text="GTA6 do Vanta (.glb)")
    self.layout.operator(IMPORT_SCENE_OT_vanta_scene.bl_idname, text="Cena do Vanta (.vanta-blender.json)")


def menu_export(self, context):
    self.layout.operator(EXPORT_SCENE_OT_vanta_scene.bl_idname, text="Cena do Vanta (.vanta-blender.json)")


CLASSES = (IMPORT_SCENE_OT_vanta_gta6, IMPORT_SCENE_OT_vanta_scene, EXPORT_SCENE_OT_vanta_scene,
           OBJECT_OT_vanta_add_placement, VIEW3D_PT_vanta_scene)


def register():
    for cls in CLASSES:
        bpy.utils.register_class(cls)
    bpy.types.TOPBAR_MT_file_import.append(menu_import)
    bpy.types.TOPBAR_MT_file_export.append(menu_export)


def unregister():
    bpy.types.TOPBAR_MT_file_export.remove(menu_export)
    bpy.types.TOPBAR_MT_file_import.remove(menu_import)
    for cls in reversed(CLASSES):
        bpy.utils.unregister_class(cls)


# --------------------------------------------------------------------------- headless

def render_preview(out_png, objs):
    """Front view of what was imported, Eevee, 900x1200."""
    scene = bpy.context.scene
    mins = Vector((1e9, 1e9, 1e9))
    maxs = Vector((-1e9, -1e9, -1e9))
    for o in objs:
        if o.type != "MESH":
            continue
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            mins = Vector(map(min, mins, w))
            maxs = Vector(map(max, maxs, w))
    center = (mins + maxs) / 2
    size = max(maxs - mins)
    cam_data = bpy.data.cameras.new("vanta_cam")
    cam = bpy.data.objects.new("vanta_cam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = center + Vector((0, -size * 2.2, size * 0.1))
    cam.rotation_euler = (1.5708, 0, 0)
    cam_data.lens = 50
    scene.camera = cam
    sun = bpy.data.objects.new("vanta_sun", bpy.data.lights.new("vanta_sun", "SUN"))
    sun.rotation_euler = (0.9, 0.2, 0.4)
    sun.data.energy = 3.0
    scene.collection.objects.link(sun)
    if scene.world is None:
        scene.world = bpy.data.worlds.new("vanta_world")
    if scene.world.node_tree is None:
        scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.35, 0.35, 0.38, 1)
        bg.inputs[1].default_value = 1.0
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try:
            scene.render.engine = eng
            break
        except TypeError:
            continue
    scene.render.resolution_x, scene.render.resolution_y = 900, 1200
    scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)


def main(argv):
    if not argv:
        raise SystemExit("usage: blender -b --python __init__.py -- <file.glb> [--no-hair] [--save out.blend] [--report out.json] [--render out.png]")
    path = argv[0]

    def opt(name):
        return argv[argv.index(name) + 1] if name in argv else None

    for o in list(bpy.data.objects):  # factory startup cube, camera, light
        bpy.data.objects.remove(o, do_unlink=True)
    if path.lower().endswith(".vanta-blender.json"):
        rep = import_vanta_scene(path, opt("--models"))
        if opt("--export-scene"):
            rep["export"] = export_vanta_scene(opt("--export-scene"), bpy.data.collections[rep["collection"]])
        rep["blender"] = bpy.app.version_string
        print("vanta_gta6 scene: " + json.dumps(rep))
        if opt("--save"):
            bpy.ops.wm.save_as_mainfile(filepath=opt("--save"))
        return
    rep = import_vanta_glb(path, with_hair="--no-hair" not in argv)
    rep["blender"] = bpy.app.version_string
    if opt("--render"):
        shapes = {pb.custom_shape for o in bpy.data.objects if o.type == "ARMATURE" for pb in o.pose.bones if pb.custom_shape}
        render_preview(opt("--render"), [o for o in bpy.data.objects if o.users_collection and o not in shapes])
        rep["render"] = opt("--render")
    print("vanta_gta6 import: " + json.dumps(rep))
    if opt("--report"):
        with open(opt("--report"), "w", encoding="utf-8") as f:
            json.dump(rep, f, indent=2)
    if opt("--save"):
        bpy.ops.wm.save_as_mainfile(filepath=opt("--save"))


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
