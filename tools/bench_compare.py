"""Compare two or more Vanta --bench JSON reports view by view.

usage: python tools/bench_compare.py baseline.json after.json [more.json ...]

Prints, per view, mean/p95 GPU and CPU frame time, mesh draws, occluded entities, VRAM, settle time,
and how far the image moved from the first report (mean absolute difference of the 32x18 luma
signature, 0-255; under ~2 is visually the same frame).
"""

import json
import sys
from pathlib import Path


def load(path):
    data = json.loads(Path(path).read_text(encoding="utf-8"))
    if data.get("format") != "vanta-bench/1":
        raise SystemExit(f"{path}: not a vanta-bench/1 report")
    return data


def stat(view, key, field="Mean"):
    value = view.get(key)
    return value.get(field) if isinstance(value, dict) else None


def fmt(value, digits=2, scale=1.0, suffix=""):
    if value is None:
        return "-"
    return f"{value / scale:.{digits}f}{suffix}"


def delta(before, after):
    if before in (None, 0) or after is None:
        return ""
    return f" ({(after - before) / before * 100:+.0f}%)"


def signature_distance(a, b):
    if not a or not b or len(a) != len(b):
        return None
    return sum(abs(x - y) for x, y in zip(a, b)) / len(a)


def main(paths):
    if len(paths) < 2:
        raise SystemExit(__doc__)
    reports = [load(p) for p in paths]
    base = reports[0]
    names = [r.get("label") or Path(p).stem for r, p in zip(reports, paths)]
    print("reports: " + " | ".join(names))
    phases = sorted({k for r in reports for k in r.get("phases_ms", {})})
    for phase in phases:
        values = [r.get("phases_ms", {}).get(phase) for r in reports]
        line = " | ".join(fmt(v, 0, 1, " ms") + (delta(values[0], v) if i else "") for i, v in enumerate(values))
        print(f"  phase {phase}: {line}")
    rows = [
        ("GPU ms mean", lambda v: stat(v, "GpuMs"), 2, 1),
        ("GPU ms p95", lambda v: stat(v, "GpuMs", "P95"), 2, 1),
        ("CPU ms mean", lambda v: stat(v, "CpuMs"), 2, 1),
        ("mesh draws", lambda v: stat(v, "MeshDraws"), 0, 1),
        ("entities", lambda v: stat(v, "Entities"), 0, 1),
        ("occluded", lambda v: stat(v, "OccludedEntities"), 0, 1),
        ("lights", lambda v: stat(v, "Lights"), 0, 1),
        ("VRAM (DXGI) MiB", lambda v: v.get("VramLocalBytes"), 0, 1 << 20),
        ("VRAM (est.) MiB", lambda v: v.get("VramEstimateBytes"), 0, 1 << 20),
        ("settle ms", lambda v: v.get("SettleMs"), 0, 1),
    ]
    for view in base["views"]:
        name = view["Name"]
        others = [next((v for v in r["views"] if v["Name"] == name), None) for r in reports]
        settled = "".join("y" if o and o.get("Settled") else "n" for o in others)
        print(f"\n== {name} (settled: {settled})")
        for label, get, digits, scale in rows:
            values = [get(o) if o else None for o in others]
            cells = [fmt(v, digits, scale) + (delta(values[0], v) if i else "") for i, v in enumerate(values)]
            print(f"  {label:18} " + " | ".join(cells))
        dists = [signature_distance(view.get("ImageSignature"), o.get("ImageSignature")) if o else None
                 for o in others[1:]]
        same = ["=" if o and o.get("ImageSha256") == view.get("ImageSha256") else fmt(d, 2)
                for o, d in zip(others[1:], dists)]
        print(f"  {'image diff':18} " + " | ".join(same))
        for o in others:
            ab = o.get("OcclusionAb") if o else None
            if not ab:
                continue
            on, off = ab["On"], ab["Off"]
            parts = []
            for key in ("CpuMs", "GpuMs", "MeshDraws"):
                a, b = (off.get(key) or {}).get("Mean"), (on.get(key) or {}).get("Mean")
                if a and b:
                    parts.append(f"{key} {a:.2f} -> {b:.2f} ({(b - a) / a * 100:+.0f}%)")
            print(f"  {'A/B occl off->on':18} " + ", ".join(parts))


if __name__ == "__main__":
    main(sys.argv[1:])
