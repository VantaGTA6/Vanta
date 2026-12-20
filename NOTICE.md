# NOTICE

Vanta is distributed under the GNU General Public License v3.0 (see `LICENSE`).

## SixNG (GPL-3.0-only)

Parts of `src/Vanta.Games.GTA6/Integration/` are ported from or derived from **SixNG**
(https://github.com/holdmysocks/SixNG, commit `9a248114`). Each folder keeps its own `NOTICE.md`
with the per-file detail.

| Feature | Folder | Source in SixNG (`crates/sixng-core/src`) | Detail |
|---|---|---|---|
| 01 TOC | `Integration/Toc` | `rpf9toc.rs`, `sixng-cli/src/main.rs` (`Cmd::Toc`) | reads the JSON of `sixng toc`; the cipher is not ported |
| 02 Names | `Integration/Names` | `meta7a.rs` (`joaat`, `asset_id`), `names.rs` | joaat, Murmur3 x64-128, `names.json` format |
| 03 Materials | `Integration/Materials` | `drawable.rs::shaders_at`, `shaderfx.rs` | reads `shader_effects.json`; the `shaders.rpf` reader is not ported |
| 04 Ped | `Integration/Ped` | `hairgen.rs`, `groom.rs`, `headdelta.rs`, `resource.rs`, `meta7a.rs`, `pso.rs`, `texusers.rs`, `wardrobe.rs`, `pedtint.rs`, `gfx10.rs`, `pedlook.rs`, `outfit.rs`, `matlib.rs`, `names.rs`; native ped assembly (commit `cee1b17a`): `export.rs` (`ped_skin`), `drawable.rs` (`scan_skeletons`), `pedskel.rs`, `hairlink.rs`, `gltf.rs` (`strands_glb`) | full table in `Integration/Ped/NOTICE.md` |
| 05 Animation | `Integration/Anim` | `anim.rs`, `resource.rs` | `anim.rs` contains MIT code from rage9-re (below). `ClipPlayer.cs` is new Vanta code |
| 06 Map | `Integration/Map` | formats of `export.rs`, `batches.rs`, `lodlinks.rs`, `interiorents.rs`, `sectorgrid.rs` | reads dumps only; `MapStreamer.cs` is new Vanta code |
| 06 Map lights | `Integration/Map/MapLights.cs` | format of `sixng lights` (`sixng-cli/src/main.rs` `Cmd::Lights`, fields from `lights.rs`) | reads `lights/<archive>/world.jsonl` only; provisional (intensity and cone units unverified) |
| 08 Physics | `Integration/Physics` | `fragphys.rs`, `cloth.rs`, `texture::f16` | fragment and cloth readers. Detail in `Integration/Physics/NOTICE.md` |
| 08 AI | `Integration/Ai` | `navmesh.rs`, `paths.rs` | navmesh and street graph readers. Detail in `Integration/Ai/NOTICE.md` |
| 08 World | `Integration/Text`, `Timecycle`, `Water` | `text.rs`, `timecycle.rs`, `water.rs` | water: grid, settings and `water_` keys only. Detail in `Integration/World/NOTICE.md` |

`tools/vanta_gta6_blender` adapts the hair-curve builder of SixNG `scripts/blender_hair_curves.py`.

## VIctory (GPL-3.0-or-later)

From **VIctory** (https://github.com/Marvisak/VIctory):

- `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6BcpackDecoder.cs` and `tools/gta6/bcpack.py` port
  `crates/victory-formats/src/bcpack.rs`, with the constant tables in `bcpack-tables.bin`.
- `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6Addrlib.cs` and `tools/gta6/addrlib.py` port the AMD addrlib
  rules of `victory-formats/src/texture.rs` (MIT, below).

## Game data

Vanta reads files from a copy of the game that you own. Data generated from those files (TOC dumps,
`names.json`, `shader_effects*.json`, map and ped dumps, SixNG indexes, test reference fixtures and the
hash-name strings file) is not part of this repository and must not be distributed.

## Third-party notices carried over from SixNG

The ported parts above inherit these notices from SixNG's `THIRD_PARTY_NOTICES.md`.

## AMD addrlib

`crates/sixng-core/src/gfx10.rs` ports the mip placement and swizzle rules for
Gfx10 2D surfaces from AMD's addrlib, which is distributed under the MIT License:

```
Copyright (c) 2007-2022 Advanced Micro Devices, Inc. All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
```


## bcpack-rs

BC1 BCPack chunks in the texture stores (`crates/sixng-core/src/ttpf.rs`)
are decoded with the `bcpack-rs` crate
(https://github.com/Ahmet-Dedeler/bcpack-rs), which is dual-licensed under
the MIT License or the Apache License 2.0. SixNG uses it under the MIT
License:

```
Copyright (c) 2026 Ahmet Dedeler

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
```

## rage9-re

`crates/sixng-core/src/anim.rs` ports the `anim.rpf` clip dictionary decoder
(clip dictionaries, clips, animations and the sequence block channel codecs)
from rage9-re by Ahmet Dedeler (https://github.com/Ahmet-Dedeler/rage9-re),
dual-licensed MIT OR Apache-2.0. It is used here under the MIT License:

```
MIT License

Copyright (c) 2026 rage9-re contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Microsoft silicon-rans

`bcpack-rs` embeds the rANS model tables of `mdu_minirans.v` from
https://github.com/microsoft/silicon-rans and ports that file's decoder.
They are distributed under the MIT License:

```
Copyright (c) Microsoft Corporation.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
```
