# SPDX-License-Identifier: GPL-3.0-or-later
# Hair-curve building adapted from SixNG scripts/blender_hair_curves.py
# (https://github.com/holdmysocks/SixNG, GPL-3.0), commit 074b4e0 (Blender 5.3 input names).
"""Importar GTA6 do Vanta: Blender add-on for the files Vanta's "Exportar para Blender" writes.

- <name>.glb from Vanta (object: mesh + armature + PNG textures, material slots in extras)
- <model>.glb + <model>.hair.glb from the ped export (SixNG `outfit --hair`)

File > Import > GTA6 do Vanta (.glb). Imports the glTF with Blender's own importer, then
1. builds the material node trees from the glTF material extras (every texture slot as an image
   node with its role; base colour, normal and emissive wired, the rest framed and left unwired
   because their channel layout is not verified),
2. turns <stem>.hair.glb next to the file into hair curves parented to the armature's head bone,
   with the head mesh as surface.

Also runs headless, for tests:
    blender -b --factory-startup --python __init__.py -- <file.glb> [--no-hair] [--save out.blend] [--report out.json] [--render out.png]
"""

bl_info = {
    "name": "Importar GTA6 do Vanta",
    "author": "Vanta GTA6 integration",
    "version": (1, 0, 0),
    "blender": (4, 2, 0),
    "location": "File > Import > GTA6 do Vanta (.glb)",
    "description": "Import GTA VI models exported by Vanta (objects) or by the Vanta ped export (SixNG), with materials and strand hair",
    "category": "Import-Export",
}

import json
import os
import struct
import sys

import bpy
from bpy.props import BoolProperty, StringProperty
from bpy_extras.io_utils import ImportHelper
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
    """[(role, param, image path or None)] for one glTF material, Vanta or SixNG extras."""
    ex = mat_json.get("extras") or {}
    out = []
    if isinstance(ex.get("slots"), list):  # Vanta
        folder = os.path.join(glb_dir, glb_stem + "_tex")
        for s in ex["slots"]:
            p = os.path.join(folder, f"{s.get('hash')}.png")
            out.append((s.get("role") or "Unknown", s.get("param") or f"slot{s.get('slot')}", p if os.path.isfile(p) else None))
    elif isinstance(ex.get("textures"), list):  # SixNG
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
        elif role == "Emissive":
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


# --------------------------------------------------------------------------- hair (from SixNG)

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


def menu_import(self, context):
    self.layout.operator(IMPORT_SCENE_OT_vanta_gta6.bl_idname, text="GTA6 do Vanta (.glb)")


def register():
    bpy.utils.register_class(IMPORT_SCENE_OT_vanta_gta6)
    bpy.types.TOPBAR_MT_file_import.append(menu_import)


def unregister():
    bpy.types.TOPBAR_MT_file_import.remove(menu_import)
    bpy.utils.unregister_class(IMPORT_SCENE_OT_vanta_gta6)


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
