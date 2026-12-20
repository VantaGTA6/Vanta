# Materials and shaders

## Purpose

Every geometry in a drawable points to a shader record: the effect (shader) it uses, its texture
slots and its numeric constants. Vanta reads these records to bind textures (albedo, normal, packed
maps, tint palettes) and, for a few effect families, to reproduce the shading in its preview renderer.

## Where in Vanta

| Path | Role |
|---|---|
| `src/Vanta.Games.GTA6/Integration/Materials/ShaderRecordReader.cs` | `ShaderRecord` (effect hash and parameter hashes) |
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6DrawableDecoder.cs` | `ExtractShaderSamplers`, render bucket, `BuildPiece` texture binding |
| `src/Vanta.Games.GTA6/Integration/Materials/TwoLayerBlendParameters.cs` | `ReadConstants`: numeric parameter values |
| `src/Vanta.Games.GTA6/Integration/Materials/StandardDirtParameters.cs`, `FourLayer*.cs` | Effect-specific constant sets |
| `src/Vanta.Games.GTA6/Integration/Materials/ShaderDatabases.cs`, `ShaderEffectsStep.cs` | Reads the shader databases of `shaders.rpf` and writes `shader_effects.json` into the index folder |
| `src/Vanta.Games.GTA6/Integration/Materials/EffectBindingsDb.cs`, `MaterialRoles.cs` | Effect texture declarations (from `shader_effects.json`) and slot roles |
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6ShaderResolver.cs`, `tools/gta6/shader.py` | Fallback classification of samplers into PBR slots |

## Structure as Vanta reads it

### Shader record (sys)

**Verified** (`NamesTests` checks that parameter hashes read from real records are the joaat of the
names in the effect table, and that the record contains them. `MaterialsTests` and
`DrawableGoldenTests` decode records from real drawables).

| Offset | Type | Meaning |
|---|---|---|
| +0x00 | u32 | Effect hash (joaat of the lowercase effect name) |
| +0x04 | 4 B | Marker `"atem"` |
| +0x08 | ptr | Table of pointers to constant buffers (one per buffer id) |
| +0x10 | ptr | Texture slot array: pointers to texture references |
| +0x20 | ptr | Parameter table |
| +0x38..+0x3F | 8 B | Shader flags; the byte at +0x3C is used as the render bucket mask. **Provisional** |

An older decoder read the u32 at the parameter table as an effect id. It is the table header, not
the effect.

### Parameter table

| Offset | Type | Meaning | Evidence |
|---|---|---|---|
| +0x01 | u8 | Number of texture parameters; numeric parameters start at this index | Verified |
| +0x04 | u8 | End index of numeric parameters | Provisional |
| +0x08 + 8i | u32, u32 | Parameter *i*: name hash, descriptor | Verified (hash) |

Numeric parameter descriptor (**Provisional**, used only for the effect families Vanta previews):
buffer id = `d & 0xFF`, byte offset in that buffer = `(d >> 8) & 0x3FFF`, float count = `d >> 22`
(1 to 4). The buffer base is the pointer at index *k* of the +0x08 table, where *k* is the rank of the
buffer id among the ids used.

### Texture slots

**Verified.** Slot *k* (the parameter position, not the effect's register index) points to a texture
reference record. Its +0x30 pointer leads to a record whose +0x08 is the texture's 64-bit hash. Vanta
resolves that hash in the texture stores ([textures.md](textures.md)) or among the resource's embedded
textures. A slot's role (albedo, normal, packed specular, tint palette and so on) comes from the
parameter **name** that the effect declares, not from the texture content.

The parameter position in the drawable and the register slot in the effect declaration can differ,
so `MaterialRoles` matches by parameter hash.

### Vertex colour and tint palettes

**Provisional.** Colour 0 in the vertex stream is not plain RGB. Vanta treats its blue channel as a row
index into an embedded one-row tint palette, and only for effect families where that was checked
visually on real assets. Other channels (ambient occlusion, emissive, dirt masks) are not interpreted.

### Effect declarations (shaders.rpf)

**Verified** (all 932 effects of the install read; slot lists checked against an independent reading).
`shaders.rpf` stores its shader databases uncompressed; each starts with the magic `SGD5`. The index
step `ShaderEffectsStep` reads them straight from the archive file (no index entry needed) and writes
`shader_effects.json` into the index folder. Per effect it keeps the texture declarations of its
variable table: a resource with scope flag 0x80 and texture kind is a material texture, the low byte
of its index is the slot, kind bit 0x40 marks an array. Each declaration carries two joaat hashes: the
shader variable and the material parameter (they differ only where the parameter is renamed). The
archive stores no names for them: names come from Vanta's built-in list, and any hash it does not
know is resolved through the name dictionary when the table is loaded.

## Not decoded yet

- Effect techniques, passes, render states and parameter blocks: the effect reader walks over them
  but keeps only the texture declarations, samplers, material constant buffers and program counts.
- Most numeric parameters and their meaning. Vanta reads constants only for two-layer blend,
  standard dirt and four-layer terrain previews. Each of those is limited to verified cases and is
  experimental.
- Shader flag bytes other than the render bucket: **Unknown**.
- Packed attribute maps (specular, smoothness, metalness ordering): **Unknown**. Vanta does not bind
  them as PBR inputs by default.
