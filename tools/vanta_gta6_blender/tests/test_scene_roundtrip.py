# SPDX-License-Identifier: GPL-3.0-or-later
"""Offline tests for the add-on's scene round-trip helpers (no Blender needed: bpy is stubbed).

    python -I tools/vanta_gta6_blender/tests/test_scene_roundtrip.py
"""
import importlib.util
import json
import os
import sys
import tempfile
import types
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))


def load_addon():
    """Import __init__.py with minimal stand-ins for the Blender modules it imports at load time."""
    def base(name):
        return type(name, (), {})

    def prop(*_args, **_kwargs):
        return None

    bpy = types.ModuleType("bpy")
    bpy.types = types.SimpleNamespace(Operator=base("Operator"), Panel=base("Panel"))
    bpy.props = types.ModuleType("bpy.props")
    bpy.props.BoolProperty = bpy.props.StringProperty = prop
    io_utils = types.ModuleType("bpy_extras.io_utils")
    io_utils.ImportHelper, io_utils.ExportHelper = base("ImportHelper"), base("ExportHelper")
    bpy_extras = types.ModuleType("bpy_extras")
    bpy_extras.io_utils = io_utils
    mathutils = types.ModuleType("mathutils")
    mathutils.Vector = tuple
    bvhtree = types.ModuleType("mathutils.bvhtree")
    bvhtree.BVHTree = object
    geometry = types.ModuleType("mathutils.geometry")
    geometry.barycentric_transform = prop
    sys.modules.update({"bpy": bpy, "bpy.props": bpy.props, "bpy_extras": bpy_extras, "bpy_extras.io_utils": io_utils,
                        "mathutils": mathutils, "mathutils.bvhtree": bvhtree, "mathutils.geometry": geometry})
    spec = importlib.util.spec_from_file_location("vanta_gta6_addon", os.path.join(HERE, "..", "__init__.py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


addon = load_addon()

# The shape Vanta's MapBlenderScene.Write produces (see MapBlenderSceneTests).
VANTA_EXPORT = {
    "format": "vanta-blender-scene", "version": 1, "generator": "Vanta", "project": "meu.vanta-map.json",
    "units": "meters", "upAxis": "Z", "origin": [105.0, 200.0, 10.0],
    "scope": ["levels.rpf@3629e6010#1", "new:6da1dc413f0e4955a0a38fff78967e25"],
    "placements": [
        {"key": "levels.rpf@3629e6010#1", "modelId": "levels.rpf@35a818010", "name": "Poste",
         "position": [100.0, 200.0, 10.0], "rotation": [0.0, 0.0, 0.47942554, 0.87758255], "scale": [1.0, 1.0, 1.0]},
        {"key": "new:6da1dc413f0e4955a0a38fff78967e25", "modelId": "levels.rpf@35a818010", "name": "Placa",
         "position": [110.0, 205.0, 11.0], "rotation": [0.0, 0.0, 0.0, 1.0], "scale": [2.0, 2.0, 2.0]},
    ],
}


class SceneRoundTrip(unittest.TestCase):
    def write(self, doc):
        fd, path = tempfile.mkstemp(suffix=".vanta-blender.json")
        with os.fdopen(fd, "w", encoding="utf-8") as f:
            json.dump(doc, f)
        self.addCleanup(os.remove, path)
        return path

    def test_reads_the_vanta_export(self):
        doc = addon.read_scene_doc(self.write(VANTA_EXPORT))
        self.assertEqual(2, len(doc["placements"]))

    def test_rejects_other_documents(self):
        for bad in ({}, {"format": "x", "version": 1, "scope": [], "placements": []},
                    {"format": "vanta-blender-scene", "version": 2, "scope": [], "placements": []},
                    {"format": "vanta-blender-scene", "version": 1, "placements": []}):
            with self.assertRaises(ValueError):
                addon.read_scene_doc(self.write(bad))

    def test_transform_round_trip_is_exact_and_reorders_the_quaternion(self):
        origin = VANTA_EXPORT["origin"]
        for p in VANTA_EXPORT["placements"]:
            loc, rot, sca = addon.placement_to_local(p, origin)
            self.assertEqual(p["rotation"][3], rot[0])  # Blender keeps w first
            back = addon.local_to_placement(p["key"], p["modelId"], p["name"], loc, rot, sca, origin)
            self.assertEqual(p, back)
        self.assertEqual((-5.0, 0.0, 0.0), addon.placement_to_local(VANTA_EXPORT["placements"][0], origin)[0])

    def test_malformed_placements_are_skipped(self):
        origin = (0.0, 0.0, 0.0)
        good = VANTA_EXPORT["placements"][0]
        for broken in ({**good, "position": [1, 2]}, {**good, "rotation": "x"}, {**good, "scale": [1, float("nan"), 1]},
                       {**good, "modelId": None}):
            self.assertIsNone(addon.placement_to_local(broken, origin))

    def test_duplicates_lose_the_key_but_the_original_keeps_it(self):
        records = [
            {"key": "k1", "object": "Poste", "recorded": "Poste"},
            {"key": "k1", "object": "Poste.001", "recorded": "Poste"},  # Shift+D copy
            {"key": "k2", "object": "Placa renomeada", "recorded": "Placa"},  # renamed, no copy
            {"key": None, "object": "Nova", "recorded": None},
        ]
        self.assertEqual(["k1", None, "k2", None], addon.resolve_keys(records))

    def test_renamed_original_with_copies_keeps_all_keys_for_vanta_to_decide(self):
        records = [{"key": "k1", "object": "A", "recorded": "Poste"}, {"key": "k1", "object": "B", "recorded": "Poste"}]
        self.assertEqual(["k1", "k1"], addon.resolve_keys(records))

    def test_export_document_keeps_scope_and_origin(self):
        meta = {"project": "meu.vanta-map.json", "origin": [1.0, 2.0, 3.0], "scope": ["k1"]}
        doc = addon.build_scene_doc(meta, [])
        self.assertEqual("vanta-blender-scene", doc["format"])
        self.assertEqual(["k1"], doc["scope"])
        self.assertEqual([1.0, 2.0, 3.0], doc["origin"])

    def test_models_of_the_scene_stay_inside_its_folder(self):
        with tempfile.TemporaryDirectory() as d:
            scene = os.path.join(d, "scene")
            os.makedirs(os.path.join(scene, "rua-modelos"))
            for path in (os.path.join(scene, "rua-modelos", "a.glb"), os.path.join(d, "fora.glb")):
                open(path, "wb").close()
            found = addon.scene_model_files({"models": {
                "levels.rpf@1": "rua-modelos/a.glb", "levels.rpf@2": "../fora.glb", "levels.rpf@3": "rua-modelos/none.glb",
                "levels.rpf@4": os.path.join(d, "fora.glb"), "levels.rpf@5": 7, "levels.rpf@6": "rua-modelos/a.exe"}}, scene)
            self.assertEqual(["levels.rpf@1"], list(found))
            self.assertEqual({}, addon.scene_model_files({}, scene))

    def test_slots_find_the_shared_texture_folder(self):
        with tempfile.TemporaryDirectory() as d:
            for folder in ("a_tex", "textures"):
                os.makedirs(os.path.join(d, folder))
            own, shared = os.path.join(d, "a_tex", "01.png"), os.path.join(d, "textures", "02.png")
            for path in (own, shared):
                open(path, "wb").close()
            mat = {"extras": {"slots": [{"hash": h, "role": "Albedo", "param": h} for h in ("01", "02", "03")]}}
            self.assertEqual([own, shared, None], [s[2] for s in addon.material_slots(mat, d, "a")])

    def test_flat_filler_pictures_do_not_glow(self):
        self.assertTrue(addon.is_placeholder((4, 4)))
        self.assertFalse(addon.is_placeholder((256, 512)))

    def test_safe_file_stem(self):
        self.assertEqual("levels.rpf_35a818010", addon.safe_file_stem("levels.rpf@35a818010"))
        self.assertEqual("modelo", addon.safe_file_stem(""))


if __name__ == "__main__":
    unittest.main()
