#!/usr/bin/env python3
"""Reduz a saida completa de `sixng shader-bindings .` ao arquivo pequeno que o EffectBindingsDb le.

Uso:
  sixng --game <jogo> --quiet shader-bindings "." > full.json      (~200 MB)
  python make_effect_bindings.py full.json shader_effects.json     (~1 MB)

Mantem por effect: nome, database, texturas (slot, parametro, variavel), e contagens de samplers,
buffers de constantes, membros e programas. Sem dependencias alem da biblioteca padrao.
"""
import json
import sys


def main(src, dst):
    with open(src, encoding="utf-8-sig") as f:
        d = json.load(f)
    out = []
    for e in d["matched_effects"]:
        progs = e.get("programs") or {}
        out.append({
            "effect": e["effect"],
            "database": e["database"],
            "textures": [
                {
                    "slot": t["slot"],
                    "param": t["parameter"]["hash"],
                    "paramName": t["parameter"]["name"],
                    "var": t["variable"]["hash"],
                    "varName": t["variable"]["name"],
                    "array": t["array"],
                    "dim": t["dimension"],
                }
                for t in e.get("textures", [])
            ],
            "samplers": len(e.get("samplers", [])),
            "constantBuffers": len(e.get("constants", [])),
            "constantMembers": sum(len(c["members"]) for c in e.get("constants", [])),
            "programs": {k: len(v) for k, v in progs.items()},
        })
    mtp = d["material_texture_parameters"]
    doc = {
        "source": "sixng shader-bindings",
        "effects": out,
        "materialTextureParameters": {"total": mtp["total"], "unnamed": mtp["unnamed"]},
    }
    with open(dst, "w", encoding="utf-8") as f:
        json.dump(doc, f, separators=(",", ":"))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
