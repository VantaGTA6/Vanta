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
| 04 Ped | `Integration/Ped` | `hairgen.rs`, `groom.rs`, `headdelta.rs`, `resource.rs`, `meta7a.rs`, `pso.rs`, `texusers.rs`, `wardrobe.rs`, `pedtint.rs`, `gfx10.rs`, `pedlook.rs`, `outfit.rs`, `matlib.rs`, `names.rs`; native ped assembly (commit `cee1b17a`): `export.rs` (`ped_skin`), `drawable.rs` (`scan_skeletons`), `pedskel.rs`, `hairlink.rs`, `gltf.rs` (`strands_glb`); clothing hides and hair colour: `pedlook.rs` (`hidden_masks_for_lod_split`, `cull_twins`), `outfit.rs` (region triangle cull), `drawable.rs` (`_REGION` stream), `hairtone.rs`, `hairexport.rs` (`slot_colour`) | full table in `Integration/Ped/NOTICE.md` |
| 05 Animation | `Integration/Anim` | `anim.rs`, `resource.rs` | `anim.rs` contains MIT code from rage9-re (below). `ClipPlayer.cs` is new Vanta code |
| 05 Cutscenes | `Integration/Anim/Cutscenes.cs` | `cutscene.rs` (catalog format, `parse_dict_name`, section ids), `anim.rs` (`join`, camera track kinds) | reads the catalog SixNG writes; the archive scan is not ported |
| 06 Map | `Integration/Map` | formats of `export.rs`, `batches.rs`, `lodlinks.rs`, `interiorents.rs`, `sectorgrid.rs` | reads dumps only; `MapStreamer.cs` is new Vanta code |
| 06 Map lights | `Integration/Map/MapLights.cs` | format of `sixng lights` (`sixng-cli/src/main.rs` `Cmd::Lights`, fields from `lights.rs`) | reads `lights/<archive>/world.jsonl` only; provisional (intensity and cone units unverified) |
| 08 Physics | `Integration/Physics` | `fragphys.rs`, `cloth.rs`, `texture::f16` | fragment and cloth readers. Detail in `Integration/Physics/NOTICE.md` |
| 08 AI | `Integration/Ai` | `navmesh.rs`, `paths.rs` | navmesh and street graph readers. Detail in `Integration/Ai/NOTICE.md` |
| 08 World | `Integration/Text`, `Timecycle`, `Water` | `text.rs`, `timecycle.rs`, `water.rs` | water: grid, settings and `water_` keys only. Detail in `Integration/World/NOTICE.md` |
| Audio | `Integration/Audio` | `audio.rs` (commit `fe174a96`) | ADAT/AWC banks, music stems, Ogg Opus, PCM WAV, XMA2 remux. Detail in `Integration/Audio/NOTICE.md` |
| Vehicles | `Integration/Vehicles` | `bounds.rs` (`wheel_discs`), `vehexport.rs` (wheel fitting, part bones) (commit `cee1b17a`) | wheel collision discs, rim/tyre fitting on the discs; the configuration tables (`vehicles.rs`) are not ported |

`tools/vanta_gta6_blender` adapts the hair-curve builder of SixNG `scripts/blender_hair_curves.py`.

## OpenSix

Ideas and small pieces adapted from **OpenSix** (https://github.com/mybugga/OpenSix): the model bone mask of a drawable
(`grmModel` +0x14 bone count, +0x28 bit mask when the count equals the skeleton's; `Gta6DrawableDecoder.ReadModelBoneMask`)
and the cutscene actor kinds read from animation names (`Gta6Cutscene.Actor`; `Integration/Anim/Cutscenes.cs`).

## VIctory (GPL-3.0-or-later)

From **VIctory** (https://github.com/Marvisak/VIctory):

- `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6BcpackDecoder.cs` and `tools/gta6/bcpack.py` port
  `crates/victory-formats/src/bcpack.rs`, with the constant tables in `bcpack-tables.bin`.
- `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6Addrlib.cs` and `tools/gta6/addrlib.py` port the AMD addrlib
  rules of `victory-formats/src/texture.rs` (MIT, below).

## rpf9-audio (MIT)

`src/Vanta.Games.GTA6/Integration/Audio` also follows the AWC/ADAT notes of **rpf9-audio**
(https://github.com/jaylikesbunda/rpf9-audio, commit `33c08397`, `docs/FORMAT.md`, `src/rpf9_audio/awc.py`).

> MIT License. Copyright (c) 2026 rpf9-audio contributors.
>
> Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated
> documentation files (the "Software"), to deal in the Software without restriction, including without limitation the
> rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit
> persons to whom the Software is furnished to do so, subject to the following conditions:
>
> The above copyright notice and this permission notice shall be included in all copies or substantial portions of the
> Software.
>
> THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE
> WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
> COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR
> OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

## Vice Lens (MIT)

`src/Vanta.Games.GTA6/Integration/Vehicles/VehicleCatalog.cs` ports the vehicle, tuning-part, rim and tyre naming rules,
and `VehicleAssembly.cs` the part-kind bone table, of **Vice Lens** (https://github.com/Librett0/vice-lens, commit
`8b8c8a84`, `crates/vice-lens/src/lens/vehicles.rs`, `crates/vice-lens/lens/lens.js`).

> MIT License. Copyright (c) 2026 the Vice Lens contributors.
>
> Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated
> documentation files (the "Software"), to deal in the Software without restriction, including without limitation the
> rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit
> persons to whom the Software is furnished to do so, subject to the following conditions:
>
> The above copyright notice and this permission notice shall be included in all copies or substantial portions of the
> Software.
>
> THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE
> WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
> COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR
> OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

## Concentus (BSD-3-Clause)

Opus audio is decoded by **Concentus** 2.2.3 (https://github.com/lostromb/concentus, NuGet package `Concentus`),
a managed C# port of the Opus reference library. Vanta uses only the managed decoder (no native library is loaded).

> Copyright (c) by various holding parties, including (but not limited to): Skype Limited, Xiph.Org Foundation,
> CSIRO, Microsoft Corporation, Jean-Marc Valin, Gregory Maxwell, Mark Borgerding, Timothy B. Terriberry,
> Logan Stromberg. All rights are reserved by their respective holders.
>
> Redistribution and use in source and binary forms, with or without modification, are permitted provided that the
> following conditions are met:
>
> * Redistributions of source code must retain the above copyright notice, this list of conditions and the following
>   disclaimer.
> * Redistributions in binary form must reproduce the above copyright notice, this list of conditions and the following
>   disclaimer in the documentation and/or other materials provided with the distribution.
> * Neither the name of Internet Society, IETF or IETF Trust, nor the names of specific contributors, may be used to
>   endorse or promote products derived from this software without specific prior written permission.
>
> THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES,
> INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
> DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
> SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
> SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY,
> WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
> OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

## OpenSix (GPL-3.0)

The script viewer's reader, disassembler and decompiler, and the RBF0 reader, are ported from **OpenSix**
(https://github.com/mybugga/OpenSix, commit `609db7b6`, GPL-3.0). Per-file detail in
`src/Vanta.Games.GTA6/Integration/Script/NOTICE.md` and `src/Vanta.Games.GTA6/Integration/Meta/NOTICE.md`.

- `Integration/Script`: `src/OpenSix.Core/Formats/Gta6/Gta6Script*.cs` (script header and tables, the 530-opcode
  table and operand encoding, listing, decompiler with lifting and structuring, syntax tree, name tables). Not ported:
  OpenSix's reader that scans the game executable for the built-in method registrations
  (`Gta6ScriptBuiltIns.FindInExecutable`) and its executable-derived cache. Native and built-in method names come only
  from tables or catalogs the user points Vanta at; none is shipped.
- `Integration/Meta/RbfFile.cs`: `src/OpenSix.Core/Formats/Meta/RbfFile.cs` (read side only; the XML-to-RBF writer
  `RbfFile.Xml.cs` is not ported).

## Lineup (GPL-3.0)

The local name cache (`src/Vanta.Games.GTA6/Integration/Names/LocalNameCache.cs`) follows the method described in
**Lineup** (https://github.com/TheAirborneCoder/Lineup, `docs/names.md`): names are learned only from the user's own
game files (hashes the files reference, matched with identifier strings found in them; a hash two words reach is
dropped). No Lineup code is ported, and no third-party name list is imported or shipped.

## Game data

Vanta reads files from a copy of the game that you own. Data generated from those files (TOC dumps,
`names.json`, `shader_effects*.json`, map and ped dumps, SixNG indexes, test reference fixtures and the
hash-name strings file, and the learned-name cache `names.local.json`) is not part of this repository and must not be distributed.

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
