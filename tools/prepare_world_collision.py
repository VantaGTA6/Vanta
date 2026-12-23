"""Prepare selected world collision GLBs (exported per levels.rpf resource by an external tool) for Vanta's optional regional collision preview."""

import argparse
import json
import math
import os
from pathlib import Path
import re
import struct
import tempfile

MAX_SIZE = 32 * 1024 * 1024
MAX_MESHES = 512
SOURCE_ID = re.compile(r"levels\.rpf@([0-9a-f]+)")


def read_glb(path):
    data = path.read_bytes()
    if len(data) < 28 or struct.unpack_from("<4sII", data) != (b"glTF", 2, len(data)):
        raise ValueError(f"Invalid GLB header in {path}")
    size, kind = struct.unpack_from("<I4s", data, 12)
    end = 20 + size
    if end + 8 > len(data) or kind != b"JSON":
        raise ValueError(f"GLB JSON chunk missing in {path}")
    model = json.loads(data[20:end])
    size, kind = struct.unpack_from("<I4s", data, end)
    if kind != b"BIN\x00" or end + 8 + size != len(data):
        raise ValueError(f"Invalid GLB binary chunk in {path}")
    if any(any(key in node for key in ("matrix", "scale", "translation", "rotation"))
           for node in model.get("nodes", [])):
        raise ValueError("Expected world-space collision geometry with no node transforms")
    return model, memoryview(data)[end + 8:]


def accessor(model, data, index, expected_type, formats):
    entry = model["accessors"][index]
    view = model["bufferViews"][entry["bufferView"]]
    if entry["type"] != expected_type or "sparse" in entry or view["buffer"] != 0:
        raise ValueError("Unsupported collision accessor layout")
    layout = struct.Struct(formats[entry["componentType"]])
    stride = view.get("byteStride", layout.size)
    start = view.get("byteOffset", 0)
    end = start + view["byteLength"]
    offset = start + entry.get("byteOffset", 0)
    count = entry["count"]
    if count < 1 or stride < layout.size or not 0 <= start <= offset <= end <= len(data):
        raise ValueError("Invalid collision accessor")
    if offset + (count - 1) * stride + layout.size > end:
        raise ValueError("Collision accessor extends beyond the buffer view")
    return [layout.unpack_from(data, offset + i * stride) for i in range(count)]


def mesh_parts(points, indices):
    """Remap triangle batches only when an accessor exceeds the engine's 16-bit index range."""
    if len(points) <= 65536:
        yield points, indices
        return
    for start in range(0, len(indices), 65535):
        part = indices[start:start + 65535]
        linked = dict.fromkeys(part)
        remap = {index: i for i, index in enumerate(linked)}
        yield [points[index] for index in linked], [remap[index] for index in part]


def clip_region(points, indices, region, exclude_upper=(False, False)):
    """Clip triangle polygons in world XY while retaining heights and winding."""
    left, bottom, right, top = region
    boundaries = ((0, left, True), (0, right, False), (1, bottom, True), (1, top, False))
    clipped_points, clipped_indices, indices_by_point = [], [], {}
    for i in range(0, len(indices), 3):
        polygon = [points[j] for j in indices[i:i + 3]]
        for axis, edge, lower in boundaries:
            if not polygon:
                break
            inside = []
            previous = polygon[-1]
            for current in polygon:
                old_inside = previous[axis] >= edge if lower else previous[axis] <= edge
                new_inside = current[axis] >= edge if lower else current[axis] <= edge
                if old_inside != new_inside:
                    a, b = sorted((previous, current))
                    t = (edge - a[axis]) / (b[axis] - a[axis])
                    inside.append(tuple(edge if j == axis else a[j] + (b[j] - a[j]) * t for j in range(3)))
                if new_inside:
                    inside.append(current)
                previous = current
            polygon = inside
        for j in range(1, len(polygon) - 1):
            triangle = polygon[0], polygon[j], polygon[j + 1]
            if len(set(triangle)) != 3:
                continue
            # Only faces lying entirely on an internal upper edge belong to the next region.
            if ((exclude_upper[0] and all(p[0] == right for p in triangle))
                    or (exclude_upper[1] and all(p[1] == top for p in triangle))):
                continue
            for point in triangle:
                index = indices_by_point.get(point)
                if index is None:
                    index = len(clipped_points)
                    indices_by_point[point] = index
                    clipped_points.append(point)
                clipped_indices.append(index)
    return clipped_points, clipped_indices


def partition_regions(region, split_x, split_y):
    if not split_x and not split_y:
        yield "", region, (False, False)
        return

    def coordinates(lower, splits, upper):
        if any(not math.isfinite(value) or not lower < value < upper for value in splits):
            raise ValueError("Split lines must be finite and strictly inside the region")
        # Collision files store float32 vertices. Use that same value for both sides of each seam.
        stored = [struct.unpack("<f", struct.pack("<f", value))[0] for value in sorted(splits)]
        edges = [lower, *stored, upper]
        if any(a >= b for a, b in zip(edges, edges[1:])):
            raise ValueError("Split lines must be distinct and inside the region at float32 precision")
        return edges

    left, bottom, right, top = region
    xs, ys = coordinates(left, split_x, right), coordinates(bottom, split_y, top)
    for j, (y0, y1) in enumerate(zip(ys, ys[1:])):
        for i, (x0, x1) in enumerate(zip(xs, xs[1:])):
            yield f"-x{i}-y{j}", (x0, y0, x1, y1), (i + 2 < len(xs), j + 2 < len(ys))


def load_meshes(path, surfaces=None):
    model, data = read_glb(path)
    meshes = []
    for mesh in model["meshes"]:
        for part in mesh["primitives"]:
            if surfaces is not None:
                material = model["materials"][part["material"]]["name"]
                if material.removeprefix("surface_") not in surfaces or not material.startswith("surface_"):
                    continue
            if part.get("mode", 4) != 4:
                raise ValueError("Expected indexed triangles in collision GLB")
            positions = accessor(model, data, part["attributes"]["POSITION"], "VEC3", {5126: "<3f"})
            # The export writes glTF coordinates as (RAGE x, RAGE z, -RAGE y).
            points = [(x, -z, y) for x, y, z in positions]
            if not all(math.isfinite(value) and abs(value) <= 100000 for p in points for value in p):
                raise ValueError("Invalid collision vertex position")
            indices = [i for i, in accessor(
                model, data, part["indices"], "SCALAR", {5121: "<B", 5123: "<H", 5125: "<I"})]
            if len(indices) % 3 or max(indices) >= len(points):
                raise ValueError("Invalid collision triangle indices")
            meshes.extend(mesh_parts(points, indices))
    if len(meshes) > MAX_MESHES or (surfaces is None and not meshes):
        raise ValueError("Unsupported number of collision mesh parts")
    return meshes


def write_tile(meshes, output):
    length = 32 + sum(8 + 12 * len(points) + 2 * len(indices) for points, indices in meshes)
    if length > MAX_SIZE:
        raise ValueError(f"Collision tile would exceed {MAX_SIZE} bytes")
    low = [min(min(p[i] for p in points) for points, _ in meshes) for i in range(3)]
    high = [max(max(p[i] for p in points) for points, _ in meshes) for i in range(3)]
    temporary = None
    try:
        with tempfile.NamedTemporaryFile(dir=output.parent, delete=False) as stream:
            temporary = Path(stream.name)
            stream.write(struct.pack("<4s6fi", b"VNC1", *low, *high, len(meshes)))
            for points, indices in meshes:
                stream.write(struct.pack("<2i", len(points), len(indices)))
                stream.writelines(struct.pack("<3f", *p) for p in points)
                stream.write(struct.pack(f"<{len(indices)}H", *indices))
        os.replace(temporary, output)
    finally:
        if temporary is not None:
            temporary.unlink(missing_ok=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("index", type=Path, help="collision/levels/index.jsonl of the collision export")
    parser.add_argument("output", type=Path)
    selection = parser.add_mutually_exclusive_group(required=True)
    selection.add_argument("--id", action="append", help="Exact reviewed levels.rpf@offset. Repeat for each resource.")
    selection.add_argument("--bbox", nargs=4, type=float, metavar=("MIN_X", "MIN_Y", "MAX_X", "MAX_Y"),
                           help="Select resources overlapping this region in RAGE world metres.")
    parser.add_argument("--surface-id", action="append",
                        help="Include an exact four-digit hexadecimal surface ID. Required with --bbox.")
    parser.add_argument("--split-x", action="append", type=float, default=[],
                        help="Split --bbox on an internal X coordinate. May be repeated.")
    parser.add_argument("--split-y", action="append", type=float, default=[],
                        help="Split --bbox on an internal Y coordinate. May be repeated.")
    args = parser.parse_args()
    ids = set(args.id or ())
    surfaces = {value.lower() for value in (args.surface_id or ())}
    if args.bbox is not None:
        x0, y0, x1, y1 = args.bbox
        if not all(map(math.isfinite, args.bbox)) or x0 >= x1 or y0 >= y1:
            parser.error("Invalid region")
        if not surfaces or any(re.fullmatch("[0-9a-f]{4}", value) is None for value in surfaces):
            parser.error("Regional selection requires reviewed four-digit --surface-id values")
        if args.output.exists():
            parser.error("Use a fresh output folder for regional selection to avoid stale collision tiles")
        try:
            regions = list(partition_regions(args.bbox, args.split_x, args.split_y))
        except (ValueError, OverflowError) as error:
            parser.error(str(error))
    elif surfaces or args.split_x or args.split_y:
        parser.error("--surface-id, --split-x and --split-y require --bbox")
    if any(SOURCE_ID.fullmatch(value) is None for value in ids):
        parser.error("Each collision resource ID must be a lowercase levels.rpf@offset")
    entries = {}
    with args.index.open(encoding="utf-8") as stream:
        for line in stream:
            entry = json.loads(line)
            key = entry["id"]
            if args.bbox is None:
                if key not in ids:
                    continue
            else:
                low, high = entry["bbox"]
                if low[0] > x1 or high[0] < x0 or low[1] > y1 or high[1] < y0:
                    continue
                if not any(mat["id"].lower() in surfaces and mat["triangles"] > 0
                           for mat in entry["materials"]):
                    continue
                if SOURCE_ID.fullmatch(key) is None:
                    parser.error(f"Invalid resource ID in index: {key}")
            if key in entries:
                parser.error(f"Duplicate resource in index: {key}")
            offset = SOURCE_ID.fullmatch(key)[1]
            path = args.index.parent / (offset + ".glb")
            if not isinstance(entry["file"], str) or Path(entry["file"]).name != path.name or not path.is_file():
                parser.error(f"Missing collision GLB beside the index for {key}")
            entries[key] = path
    if missing := ids - entries.keys():
        parser.error("Missing collision IDs: " + ", ".join(sorted(missing)))
    if not entries:
        parser.error("No collision resources match the selection")
    def convert(directory, selected_surfaces, regions):
        converted = []
        for key, path in sorted(entries.items()):
            meshes = load_meshes(path, selected_surfaces)
            if not meshes:
                parser.error(f"Selected surface IDs are missing from {path.name}")
            for suffix, region, exclude_upper in regions:
                regional_meshes = meshes if region is None else []
                if region is not None:
                    for points, indices in meshes:
                        clipped_points, clipped_indices = clip_region(points, indices, region, exclude_upper)
                        if clipped_indices:
                            regional_meshes.extend(mesh_parts(clipped_points, clipped_indices))
                if not regional_meshes:
                    continue
                if len(regional_meshes) > MAX_MESHES:
                    parser.error(f"Too many collision mesh parts after clipping {path.name}")
                output = directory / (path.stem + suffix + ".vanta-collision")
                write_tile(regional_meshes, output)
                converted.append((key, output.name))
        return converted

    if args.bbox is None:
        args.output.mkdir(parents=True, exist_ok=True)
        converted = convert(args.output, None, [("", None, None)])
    else:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(dir=args.output.parent) as temporary:
            staged = Path(temporary) / "tiles"
            staged.mkdir()
            converted = convert(staged, surfaces, regions)
            if not converted:
                parser.error("No collision triangles intersect the region")
            staged.rename(args.output)
    for key, name in converted:
        print(f"{key} -> {name}")


if __name__ == "__main__":
    main()
