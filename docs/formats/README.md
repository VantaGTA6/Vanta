# GTA VI format notes

These notes describe the GTA VI (RAGE 9) file formats **as Vanta's code reads them**. They are not a
complete specification: anything Vanta does not decode is listed under "Not decoded yet" in each file.

All offsets are hexadecimal and relative to the start of the structure being described. Integers are
little-endian unless a section says otherwise. "sys" is a resource's system (virtual) segment and "gfx"
its graphics (physical) segment; see [resources.md](resources.md).

The notes cover the console build that Vanta has been tested against. Vanta ships no game data, and
these notes contain none: no asset names, hashes, dumps or sample values from game files.

## Evidence levels

Each section carries one of these labels:

- **Verified**: Vanta's code reads it from real game files and the result is checked. The check is
  named (a test class, a comparison with a reference export of the same file, or a round trip). Most of these
  tests need a local copy of the game and skip without one.
- **Provisional**: Vanta's code reads it, but what a field means is a hypothesis, or no check exists.
- **Unknown**: the bytes are there, but Vanta does not know what they mean.

## Index

| Format | Implemented in (repo-relative) | Evidence | Status |
|---|---|---|---|
| [RPF9 archives](rpf9-archives.md) | `src/Vanta.Games.GTA6/Vanta.Games.GTA6.RPF9/Rpf9File.cs`, `Integration/Toc/` | Verified (magic, payload carving); TOC: external tools | Read-only. The TOC is encrypted; Vanta relies on an external listing. No writing or repacking. |
| [Resources (sys/gfx paging)](resources.md) | `Rpf9File.LoadResourceSegments`, `Integration/Ped/PedResource.cs`, `Integration/Anim/ClipDictionaryLoader.cs` | Verified | Chained zlib streams split into sys and gfx segments. |
| [Name hashes](names-hashes.md) | `Integration/Names/NameHash.cs`, `NameDictionary.cs` | Verified | joaat and Murmur3 x64-128. Names come from an external dictionary. |
| [Textures (RDS5/ETPF, BCPack, detiling)](textures.md) | `Rpf9File.cs`, `Gta6TextureDecoder.cs`, `Gta6Addrlib.cs`, `Gta6BcpackDecoder.cs` | Verified (golden SHA-256 against a reference decode); BCPack modes partly Provisional | Texture stores, format table, RDNA2 detiling and BCPack decoding to DDS. |
| [Drawables (meshes, vertex layout, skeletons)](drawables.md) | `Gta6DrawableDecoder.cs`, `Gta6SkeletonDecoder.cs`, `Gta6DrawableEncoder.cs` | Verified (decoder); encoder Provisional | World, fragment, ped and dictionary drawables, LOD0 to LOD3, meshlets, skinning. |
| [Bounds and physics](bounds-physics.md) | `Gta6BoundsDecoder.cs`, `Integration/Physics/` | Verified (reader); some type codes Provisional | phBound hierarchies, fragment physics, cloth and soft-body volumes. |
| [PSO and meta](pso-meta.md) | `Gta6PsoDecoder.cs`, `Integration/Ped/Meta7a.cs` | 0x7a meta Verified; PSIN PSO Provisional | Self-describing metadata to XML or JSON. |
| [Materials and shaders](materials-shaders.md) | `Integration/Materials/`, `Gta6DrawableDecoder.cs` | Record layout Verified; parameter roles Provisional | Shader records in drawables. Effect bindings come from an external dump. |
| [Map placements](map-placements.md) | `Integration/Map/MapDump.cs`, `MapModels.cs` | Unknown (binary); Vanta reads external dumps | Vanta does not decode map resources itself. |
| [Animation clips](animation-clips.md) | `Integration/Anim/` | Verified | crClipDictionary reader. Not connected to the Explorer UI. |
| [Faces](faces.md) | `Integration/Face/` | Verified (estimated eye angle) | Facial expressions in the Scenes section. |
| [Peds (groom, head deltas, wardrobe)](peds.md) | `Integration/Ped/` | Verified (readers); assembly needs external indexes | Library code only; no viewer uses it yet. |
| [Text tables](text-tables.md) | `Integration/Text/` | Verified | Label hash to UTF-8 string tables. |
| [Timecycle](timecycle.md) | `Integration/Timecycle/` | Verified | Weather and modifier XML documents. |
| [Navmesh and paths](navmesh-paths.md) | `Integration/Ai/` | Verified against reference output; some fields Unknown | Navmesh tiles and the street graph. No engine consumer. |
| [Audio banks](audio-banks.md) | `Integration/Audio/` | Verified (synthetic banks); XMA2 not decoded | ADAT/AWC containers: Opus, PCM16 and PCM float32. |
| [Scripts and RBF0](scripts.md) | `Integration/Script/`, `Integration/Meta/RbfFile.cs` | Synthetic tests only | Compiled script modules (when readable) and RBF0 binary XML. |
| [Water](water.md) | `Integration/Water/`, `Gta6WaterMaskBuilder.cs` | Grids Verified; heightmap decoding Provisional | Grid and settings XML, plus a heightmap-based water mask. Tile pixels are not decoded. |

Paths without a `src/...` prefix are under `src/Vanta.Games.GTA6/Vanta.Games.GTA6/` (decoders) or
`src/Vanta.Games.GTA6/Integration/`. The Python decoders in `tools/gta6/` mirror the C# drawable,
texture, bounds, skeleton and PSO decoders.

## Not covered

Vanta has no decoder for cutscenes, lights, vehicles (beyond a single hard-coded material
preview) or map placement binaries. No notes are written for those.
