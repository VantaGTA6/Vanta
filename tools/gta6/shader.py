"""RAGE 9 shader preset classification into PBR material slots (albedo, normal, attrs)."""

from __future__ import annotations

from dataclasses import dataclass
from typing import Dict, Optional

from .rpf9 import EtpfEntry, TtpfIndex
from .texture import lookup_format

# Observed RAGE 9 shader effect IDs at (shader + 0x20 -> u32[0])
EFFECT_PED_CLOTH = 0x00000401
EFFECT_WORLD_PROP = 0x00000701
EFFECT_PED_HEAD = 0x00000901
EFFECT_DEMON_HEAD = 0x00000C01


@dataclass(frozen=True)
class PbrMaterialSlots:
    effect_id: int
    albedo: Optional[EtpfEntry] = None
    normal: Optional[EtpfEntry] = None
    attrs: Optional[EtpfEntry] = None


def classify_shader_slots(
    effect_id: int,
    samplers: Dict[int, int],
    ttpf_index: TtpfIndex,
) -> PbrMaterialSlots:
    """Resolve sampler hashes against ETPF and assign semantic PBR roles."""
    resolved: Dict[int, EtpfEntry] = {}
    kinds: Dict[int, str] = {}
    for k, h64 in sorted(samplers.items()):
        ent = ttpf_index.resolve(h64)
        if ent is not None:
            resolved[k] = ent
            kinds[k] = lookup_format(ent.format_code, 0, ent.width, ent.height).kind

    normal: Optional[EtpfEntry] = None
    albedo: Optional[EtpfEntry] = None
    attrs: Optional[EtpfEntry] = None
    used_keys = set()

    # 1) Normal map: explicit BC5 format wins unconditionally
    for k, ent in resolved.items():
        if kinds[k] == "BC5" and ent.width >= 16 and ent.height >= 16:
            normal = ent
            used_keys.add(k)
            break

    # 2) Albedo preference order by shader effect preset
    if effect_id in (EFFECT_PED_HEAD, EFFECT_DEMON_HEAD):
        albedo_pref = (1, 0, 5, 6)
    else:
        albedo_pref = (0, 1, 3, 5)

    for k in albedo_pref:
        if k in resolved and k not in used_keys:
            ent = resolved[k]
            if ent.width >= 16 and ent.height >= 16 and kinds[k] in ("BC1", "BC7"):
                albedo = ent
                used_keys.add(k)
                break
    if albedo is None:
        for k, ent in resolved.items():
            if k not in used_keys and kinds[k] in ("BC1", "BC7"):
                albedo = ent
                used_keys.add(k)
                break

    # 3) Attrs / roughness / spec mask: prefer BC4, else preset slots (s3 on ped, s5/s6 on world)
    for k, ent in resolved.items():
        if k not in used_keys and kinds[k] == "BC4" and ent.width >= 16:
            attrs = ent
            used_keys.add(k)
            break
    if attrs is None:
        attrs_pref = (3, 2, 5, 6) if effect_id == EFFECT_PED_CLOTH else (5, 6, 3, 4)
        for k in attrs_pref:
            if k in resolved and k not in used_keys and resolved[k].width >= 16:
                attrs = resolved[k]
                used_keys.add(k)
                break

    return PbrMaterialSlots(effect_id=effect_id, albedo=albedo, normal=normal, attrs=attrs)
