"""CLI entrypoint for the GTA VI offline inspection & export toolkit."""

from __future__ import annotations

import argparse
import json
import os
import sys
from typing import Dict, List

from .bounds import decode_bounds
from .drawable import DecodedDrawable, decode_drawable
from .gltf_export import export_glb, export_obj
from .meta import decode_meta_to_xml, parse_pso
from .rpf9 import TtpfIndex, load_resource_chunks, read_rpf9_header
from .skeleton import decode_skeleton
from .texture import extract_etpf_dds

MANIFEST_PATH = os.path.join(os.path.dirname(__file__), "manifest.json")


def _load_manifest() -> Dict:
    with open(MANIFEST_PATH, "r", encoding="utf-8") as f:
        return json.load(f)


def _resolve_targets(manifest: Dict, names: List[str]) -> List[tuple]:
    assets = manifest["assets"]
    out = []
    for n in names:
        if n in assets:
            a = assets[n]
            out.append((n, a["rpf"], int(a["offset"], 16), a.get("kind", "auto")))
        else:
            # Match by group name
            grp = [(k, v["rpf"], int(v["offset"], 16), v.get("kind", "auto")) for k, v in assets.items() if v.get("group") == n]
            if grp:
                out.extend(grp)
            else:
                raise SystemExit(f"Unknown asset or group: {n}")
    return out


def cmd_list(args: argparse.Namespace) -> None:
    m = _load_manifest()
    print(f"Manifest build: {m['build']} ({len(m['assets'])} assets)")
    for k, v in m["assets"].items():
        grp = f" [{v['group']}]" if "group" in v else ""
        print(f"  {k:24s} {v['rpf']:12s} {v['offset']:12s} ({v['kind']}){grp}")


def cmd_info(args: argparse.Namespace) -> None:
    m = _load_manifest()
    game_dir = args.game or os.environ.get("GTA6_GAME_DIR") or m["default_game_folder"]
    if args.rpf:
        hdr = read_rpf9_header(os.path.join(game_dir, args.rpf))
        print(f"RPF9 {args.rpf}: entries={hdr.entry_count} headerEnd=0x{hdr.header_section_end:X} flags=0x{hdr.flags:02X}")
        return
    for name, rpf, off, kind in _resolve_targets(m, args.assets):
        d1, d2 = load_resource_chunks(os.path.join(game_dir, rpf), off, kind=kind)
        drw = decode_drawable(d1, d2, name=name)
        print(f"{name}: layout={drw.layout_kind} d1={len(d1)}B d2={len(d2)}B geoms={len(drw.geometries)} shaders={len(drw.shader_samplers)}")
        for g in drw.geometries:
            n_src = "oct10" if g.normals_from_game else "smooth"
            skin = "skin8" if g.weights0 is not None else "rigid"
            print(
                f"  g[{g.geom_index:02d}] sh={g.shader_index:02d} axis={g.minor_axis} "
                f"v={len(g.positions):5d} t={len(g.triangles):5d} n={n_src:6s} uv={'yes' if g.uv0 is not None else 'no ':3s} {skin}"
            )


def cmd_export(args: argparse.Namespace) -> None:
    m = _load_manifest()
    game_dir = args.game or os.environ.get("GTA6_GAME_DIR") or m["default_game_folder"]
    targets = _resolve_targets(m, args.assets)
    drawables: List[DecodedDrawable] = []
    for name, rpf, off, kind in targets:
        d1, d2 = load_resource_chunks(os.path.join(game_dir, rpf), off, kind=kind)
        drw = decode_drawable(d1, d2, name=name)
        drawables.append(drw)

    skel = None
    if args.skeleton:
        sn, srpf, soff, skind = _resolve_targets(m, [args.skeleton])[0]
        sd1, _ = load_resource_chunks(os.path.join(game_dir, srpf), soff, kind=skind)
        skel = decode_skeleton(sd1, name=sn)
        if skel is None:
            raise SystemExit(f"No Rsc9Skeleton found in {args.skeleton}")

    embed_idx = TtpfIndex(game_dir) if args.embed_textures else None
    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    if args.out.lower().endswith(".obj"):
        stats = export_obj(drawables, args.out)
    else:
        stats = export_glb(
            drawables,
            args.out,
            yup=not args.zup,
            skeleton=skel,
            embed_textures=embed_idx,
            all_lods=args.all_lods,
        )
    print(f"Exported {args.out}: {stats}")

    if args.textures_dir:
        os.makedirs(args.textures_dir, exist_ok=True)
        idx = TtpfIndex(game_dir)
        hashes = {h for d in drawables for s in d.shader_samplers.values() for h in s.values()}
        ok = skipped = 0
        for h in sorted(hashes):
            ent = idx.resolve(h)
            if ent is None:
                continue
            dds, fmt, status = extract_etpf_dds(ent)
            if dds is not None:
                out_dds = os.path.join(args.textures_dir, f"0x{h:016x}_{fmt.kind}_fmt{ent.format_code:03x}_{ent.width}x{ent.height}.dds")
                with open(out_dds, "wb") as f:
                    f.write(dds)
                ok += 1
            else:
                skipped += 1
                if args.verbose:
                    print(f"  skip 0x{h:016x} ({ent.width}x{ent.height} fmt=0x{ent.format_code:03x}): {status}")
        print(f"Textures ({idx.file_count} .ttpf indexed): {ok} DDS written, {skipped} skipped (non-zlib/BCPack or mip mismatch)")


def cmd_bounds(args: argparse.Namespace) -> None:
    m = _load_manifest()
    game_dir = args.game or os.environ.get("GTA6_GAME_DIR") or m["default_game_folder"]
    for name, rpf, off, kind in _resolve_targets(m, args.assets):
        d1, _ = load_resource_chunks(os.path.join(game_dir, rpf), off, kind=kind)
        b = decode_bounds(d1)
        if b is None:
            print(f"{name}: no phBound found")
            continue
        print(f"{name}: {b.type_name} @0x{b.offset:05X} rad={b.sphere_radius:.3f} children={len(b.children)} min={[round(v,3) for v in b.box_min]} max={[round(v,3) for v in b.box_max]}")
        for i, c in enumerate(b.children):
            extra = f" r={c.capsule_radius:.3f} len={c.capsule_length:.3f}" if c.bound_type == 2 else ""
            pos = [round(float(x), 3) for x in c.transform[3, :3]] if c.transform is not None else [0, 0, 0]
            print(f"  [{i:02d}] {c.type_name:8s} @0x{c.offset:05X} rad={c.sphere_radius:.3f}{extra} pos={pos}")


def cmd_meta(args: argparse.Namespace) -> None:
    import zlib
    m = _load_manifest()
    game_dir = args.game or os.environ.get("GTA6_GAME_DIR") or m["default_game_folder"]
    rpf_path = os.path.join(game_dir, args.rpf)
    off = int(args.offset, 16)
    with open(rpf_path, "rb") as f:
        f.seek(off)
        dec = zlib.decompressobj().decompress(f.read(4 * 1024 * 1024))
    xml_text = decode_meta_to_xml(dec)
    if args.out:
        os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
        with open(args.out, "w", encoding="utf-8") as f:
            f.write(xml_text)
        print(f"Wrote {len(xml_text)} chars XML to {args.out}")
    else:
        print(xml_text[:2000])


def main(argv: List[str] | None = None) -> None:
    ap = argparse.ArgumentParser(prog="python -m tools.gta6", description="GTA VI (RAGE 9) inspection & export CLI")
    ap.add_argument("--game", help="Path to GTA6 game folder (defaults to manifest)")
    sub = ap.add_subparsers(dest="cmd", required=True)

    p_list = sub.add_parser("list", help="List known assets/groups in manifest.json")
    p_list.set_defaults(func=cmd_list)

    p_info = sub.add_parser("info", help="Inspect asset(s) or RPF9 header")
    p_info.add_argument("assets", nargs="*", help="Asset or group names from manifest")
    p_info.add_argument("--rpf", help="Inspect RPF9 header of this archive instead")
    p_info.set_defaults(func=cmd_info)

    p_exp = sub.add_parser("export", help="Export asset(s) or group(s) to .glb (default) or .obj")
    p_exp.add_argument("assets", nargs="+", help="Asset or group names from manifest")
    p_exp.add_argument("-o", "--out", required=True, help="Output .glb or .obj path")
    p_exp.add_argument("--zup", action="store_true", help="Keep RAGE Z-up coordinates in glTF")
    p_exp.add_argument("--skeleton", help="Optional manifest asset containing Rsc9Skeleton (#ft) for glTF skinning")
    p_exp.add_argument("--embed-textures", action="store_true", help="Embed decoded BC1/BC4/BC5 PBR textures as PNG in .glb")
    p_exp.add_argument("--all-lods", action="store_true", help="Include LOD 1..3 geometries in export")
    p_exp.add_argument("--textures-dir", help="Also extract resolved ETPF textures as DX10 .dds into this folder")
    p_exp.add_argument("-v", "--verbose", action="store_true")
    p_exp.set_defaults(func=cmd_export)

    p_bnd = sub.add_parser("bounds", help="Inspect RAGE 9 phBound collision hierarchy")
    p_bnd.add_argument("assets", nargs="+", help="Asset names from manifest (e.g. owl_skel)")
    p_bnd.set_defaults(func=cmd_bounds)

    p_meta = sub.add_parser("meta", help="Decode a carved PRD0 PSO or XML chunk from an RPF9 to XML")
    p_meta.add_argument("rpf", help="RPF filename (e.g. data.rpf, levels.rpf, common.rpf)")
    p_meta.add_argument("offset", help="Hex offset of zlib stream (e.g. 0x00012330)")
    p_meta.add_argument("-o", "--out", help="Optional output .xml path")
    p_meta.set_defaults(func=cmd_meta)

    args = ap.parse_args(argv)
    args.func(args)


if __name__ == "__main__":
    main()
