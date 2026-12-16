"""Exercise the live GTA VI editor and capture reproducible render evidence."""

import argparse
import base64
import json
import math
from pathlib import Path
import time

from vanta_diagnostics import call_vanta


TOWER = "bk_04_building_02"
PROP = "prop_am_barrier_concrete_01c"
TOWER_POSE = ([-95, -945, 90], [1.4, -0.15, 0])
GRASS_POSE = ([-58, -945, 10.2], [-1.5707963, 0.24, 0])
DESTINATION = [-2765, -943, 91]
DESTINATION_POSE = ([-2780, -943, 91], [math.pi / 2, 0, 0])


def require(condition, message):
    if not condition:
        raise RuntimeError(message)


def same_vector(actual, expected):
    return len(actual) == len(expected) and all(
        math.isclose(a, b, rel_tol=0, abs_tol=0.0003) for a, b in zip(actual, expected)
    )


def wait_for(probe, predicate, description, seconds=150):
    deadline = time.monotonic() + seconds
    last = None
    while time.monotonic() < deadline:
        try:
            last = probe()
            if predicate(last):
                return last
        except (OSError, RuntimeError) as error:
            last = str(error)
        time.sleep(1)
    raise RuntimeError(f"Timed out waiting for {description}. Last response: {last!s:.350}")


def verify(pid, output):
    def call(command, **arguments):
        return call_vanta(command, arguments, pid)

    def edit(action, **arguments):
        return call("edit_map", action=action, **arguments)

    def set_camera(pose):
        return call("set_camera", position=pose[0], rotation=pose[1])

    def inspect(filter_text):
        return call("inspect_lod", filter=filter_text)

    def capture(name):
        frame = call("capture")
        require(frame["Width"] > 0 and frame["Height"] > 0, "Capture returned invalid dimensions.")
        (output / f"{name}.png").write_bytes(base64.b64decode(frame["Png"], validate=True))

    def save(path):
        state = edit("save", path=str(path))
        require(not state["HasUnsavedChanges"], "The saved project is still marked dirty.")
        return json.loads(path.read_text(encoding="utf-8"))["placements"]

    status = wait_for(lambda: edit("status"), lambda _: True, "the map editor")
    require(not status["HasUnsavedChanges"] and status["ProjectPath"] is None and status["Selection"] is None,
            "Use a dedicated Vanta instance with a blank map project and no selection.")
    camera_before = call("camera")
    output.mkdir(parents=True, exist_ok=False)
    project = output / "verification.vanta-map.json"
    failure_project = output / "verification-incomplete.vanta-map.json"
    report = {}

    try:
        set_camera(TOWER_POSE)
        original = wait_for(lambda: edit("select", point=[0.47, 0.50]),
                            lambda s: (s["Selection"] or {}).get("Name") == TOWER, "the editable Pegassi tower")["Selection"]
        pos = [original["Position"][0] + 8, *original["Position"][1:]]
        orientation = [0, 0, 0.258819, 0.965926]
        scale = [1.1, 1.1, 1.1]
        for action, argument, field, vector in (
            ("move", "position", "Position", pos),
            ("rotate", "orientation", "Orientation", orientation),
            ("scale", "scale", "Scale", scale),
        ):
            state = edit(action, **{argument: vector})
            require(state["HasUnsavedChanges"] and same_vector(state["Selection"][field], vector),
                    f"The editor did not apply {action}.")
        require(same_vector(edit("undo")["Selection"]["Scale"], original["Scale"]), "Undo did not restore scale.")
        require(same_vector(edit("redo")["Selection"]["Scale"], scale), "Redo did not restore scale.")
        saved = save(project)
        require(len(saved) == 1 and same_vector(saved[0]["position"], pos), "Tower movement was not saved.")
        key = saved[0]["key"]
        edit("new")
        wait_for(lambda: inspect(TOWER),
                 lambda s: any(e["Key"] == key and e["SubmittedToStream"] for e in s["Entities"]),
                 "the original building after resetting the project")
        edit("open", path=str(project))
        report["tower"] = wait_for(lambda: inspect(TOWER),
                                   lambda s: any(e["Key"] == key and e["SubmittedToStream"]
                                                 for e in s["ProjectPlacements"]),
                                   "the edited tower after reopening")
        require(all(e["Key"] != key for e in report["tower"]["Entities"]), "The original tower is still in the scene.")
        wait_for(lambda: edit("select", point=[0.47, 0.50])["Selection"],
                 lambda s: s and s["Name"] == TOWER and same_vector(s["Position"], pos),
                 "the reopened tower in the viewport")
        edit("rotate", orientation=original["Orientation"])
        edit("scale", scale=original["Scale"])
        edit("move", position=original["Position"])
        require(not save(output / "restored-base.vanta-map.json"), "Restoring the original transform left an override.")
        edit("open", path=str(project))
        invalid_project = output / "invalid.vanta-map.json"
        invalid_project.write_text('{"version":0,"placements":[]}', encoding="utf-8")
        try:
            edit("open", path=str(invalid_project))
        except RuntimeError:
            require(edit("status")["ProjectPath"] == str(project), "A rejected project replaced the open one.")
        else:
            raise RuntimeError("The editor accepted an unsupported project version.")
        print("OK tower selection, transforms, history, save and reopen", flush=True)

        matches = edit("search", filter=PROP)
        model = next(m["ModelId"] for m in matches if m["Name"] == PROP)
        edit("add", model=model)
        edit("duplicate")
        require(len(save(project)) == 3, "Adding and duplicating should create two placements.")
        edit("delete")
        require(len(save(project)) == 2, "Deleting a new placement did not remove it.")
        edit("undo")
        require(len(save(project)) == 3, "Undoing the deletion did not restore the placement.")
        edit("redo")
        require(len(save(project)) == 2, "Redoing the deletion did not remove the placement.")
        edit("add", model=model)
        edit("copy")
        edit("paste")
        require(len(save(project)) == 4, "Pasting did not add the copied placement.")
        edit("cut")
        require(len(save(project)) == 3, "Cutting did not remove the selected placement.")
        edit("paste")
        edit("move", position=DESTINATION)
        moved = next(p for p in save(project) if same_vector(p["position"], DESTINATION))
        set_camera(DESTINATION_POSE)
        report["relocated_prop"] = wait_for(lambda: inspect(moved["key"]),
                                            lambda s: any(e["Key"] == moved["key"] and e["SubmittedToStream"]
                                                          for e in s["ProjectPlacements"]),
                                            "the relocated prop in a different sector")
        print("OK catalog, add, duplicate, clipboard, remove and stream a relocated object", flush=True)

        export_path = output / "verification.sixm-scene.json"
        export_args = dict(path=str(export_path), world_id="vanta-qa", package_version="1.0.0",
                           position=GRASS_POSE[0])
        try:
            edit("export_sixm_scene", **export_args)
        except RuntimeError:
            require(not export_path.exists(), "An unsupported project emitted an export.")
        else:
            raise RuntimeError("SixM export silently accepted an edit to the base map.")
        edit("new")
        set_camera(GRASS_POSE)
        edit("add", model=model)
        save(output / "additive.vanta-map.json")
        report["sixm"] = edit("export_sixm_scene", **export_args)
        require(report["sixm"]["ExportedEntities"] == 2 and export_path.is_file(),
                "SixM export should contain the added prop and the explicit spawn.")
        edit("new")
        print("OK SixM scene export and rejection of unsupported changes", flush=True)

        report["ground"] = wait_for(lambda: inspect("s02_w01_016_hd"),
                                    lambda s: not s["AnotherPassRequested"]
                                    and s["GrassBatchesSubmitted"] > 0
                                    and s["GrassBatchesSubmitted"] == s["GrassBatchesInRange"],
                                    "the ground scene and grass batches")
        time.sleep(1)
        report["ground_pick"] = call("pick", point=[0.50, 0.65])
        require(report["ground_pick"]["Hit"], "The loaded ground scene cannot be picked.")
        capture("pegassi-ground")
        print("OK ground streaming, grass and frame capture", flush=True)
    finally:
        (output / "report.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
        status = edit("status")
        if status["HasUnsavedChanges"]:
            edit("save", path=str(failure_project))
        edit("new")
        set_camera((camera_before["Position"], camera_before["Rotation"]))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--pid", required=True, type=int, help="PID of a dedicated Vanta instance with --diagnostics")
    parser.add_argument("output", type=Path, help="New directory for the project, report and screenshot")
    args = parser.parse_args()
    verify(args.pid, args.output.resolve())
