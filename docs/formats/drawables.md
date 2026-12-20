# Drawables: models, vertex streams, meshlets, skeletons

## Purpose

Drawables hold renderable geometry: world props and buildings (`.#dr`), drawable dictionaries
(`.#dd`), fragments (`.#ft`) and ped components. Vanta decodes them to meshes for the viewers, the
World Editor and GLB export.

## Where in Vanta

| Path | Role |
|---|---|
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6DrawableDecoder.cs` | `DecodeDrawable`, `TryDecodeLodDrawableAt`, `DecodeQuantizedGeometry`, `DecodeMeshletIndices`, `FindDictionaryMembers`, `DecodePhysicalScan` |
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6SkeletonDecoder.cs` | `DecodeSkeleton` |
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6DrawableEncoder.cs` | Writes a world drawable (sys, gfx) from decoded meshes |
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6GltfConverter.cs` | GLB export and GLB import into the encoder |
| `tools/gta6/drawable.py`, `skeleton.py`, `encoder.py` | Python mirror |

## Structure as Vanta reads it

Evidence for this page: **Verified** by `DrawableGoldenTests`, which decodes fixed resources from the
game and asserts geometry, vertex and triangle counts, LOD count, a skeleton's bone count and root bone
name, and material inputs. Unless marked otherwise, every field below is used on that path.

### Root layouts (sys)

`DecodeDrawable` tries these in order:

| Layout | Entry | Notes |
|---|---|---|
| World drawable | drawable at sys+0x00 | |
| Fragment | pointer at sys+0x18 → drawable | |
| Ped component | pointer at sys+0x30 → `{+0x08 shader ptr, +0x10 model ptr}` | One model, one shader |
| Dictionary member | sys strings ending in `.#dr`; a pointer to the name at root+0xA8 identifies the root | Root must have a valid LOD table |
| Fallback | Scan gfx for vertex blocks | **Provisional** |

### Drawable

| Offset | Type | Meaning |
|---|---|---|
| +0x10 | ptr | Shader group |
| +0x18 | ptr | Skeleton (world drawables), see below |
| +0x50, +0x58, +0x60, +0x68 | ptr ×4 | LOD 0 to 3 entries |
| +0x70 | f32 ×4 | LOD distances |

When the LOD 1 to 3 pointers are empty, some drawables pack LOD entries contiguously after LOD 0
(16 bytes each). Vanta accepts them only if their count equals their capacity (**Provisional**).

Shader group: +0x10 pointer array, +0x18 u16 count. If the count is 0, Vanta counts consecutive
pointers to shader records (marker `"atem"` at +4). See [materials-shaders.md](materials-shaders.md).

LOD entry: +0x00 pointer to the model array, +0x08 u16 count, +0x0A u16 capacity.

### Model

| Offset | Type | Meaning |
|---|---|---|
| +0x08 | ptr | Geometry pointer array |
| +0x10 | u16 | Geometry count |
| +0x0C / +0x20 | u16 / ptr | Bone palette (joaat bone hashes) used by joint indices; also tried at +0x14 / +0x28. Accepted only if strictly ascending. **Provisional** |
| +0x20 | ptr | Shader index per geometry (u16 each) |
| +0x34 | u8 | Model mask byte; kept, meaning **Unknown** |

### Geometry

+0x08 points to a vertex buffer whose +0x18 is a gfx pointer to the vertex block. +0x40 points to a
pointer to the index (meshlet) buffer, whose +0x18 is a gfx pointer to the meshlet data.

### Vertex block (gfx)

| Offset | Type | Meaning |
|---|---|---|
| +0x00 | u32 ×23 | Stream descriptors, one per slot: byte offset = `(w >> 8) × 2`, format = `w & 0xFF`, 0 = absent |
| +0x60 | f32 ×3 | Quantization origin |
| +0x6C | u32 | Minor axis (0, 1 or 2) |
| +0x70 | f32 ×3 | Quantization step |
| +0x7C | f32 | Always 4.0 (Vanta uses it as a validity check) |
| +0x80 | 8 B × V | Positions |

The vertex count is the gap from slot 0 to the next stream divided by the position stride. The size of
each element is the gap to the next stream divided by the vertex count.

Quantized positions: from the two u32 words u0, u1, `p0 = (u0 >> 16 & 0xFFFF) << 8 | (u0 & 0xFF)`
(24 bits), `p1 = (u1 & 0xFFFF) << 8 | (u0 >> 8 & 0xFF)` (24 bits), `p2 = u1 >> 16` (16 bits). Each is
scaled by step and offset by origin. The minor axis decides which world axis the 16-bit component
belongs to.

Float layout: when descriptor 0 equals `0x00003063`, positions are f32 ×3 at +0x60 (no quantization
header).

| Slot | Content | Formats seen in code |
|---|---|---|
| 0 | Position | quantized, or `0x63` f32 ×3 |
| 1 | Colour 0 (packed AO, tint index, masks; not plain RGB) | 4 bytes |
| 2 | Normal and tangent | 4 or 8 bytes, or `0x63` f32 ×3 normals |
| 3 | UV0 | `0x42` f32 ×2, `0x28` s16 ×2 / 8192 |
| 4 | UV1 (UV0 if slot 3 is absent) | as slot 3 |
| 6 / 7 | Weights for influences 1–4 / 5–8 | `0x26` u8 ×4 |
| 8 / 9 | Joints for influences 1–4 / 5–8 | `0x25` u8 ×4, `0x4A` u16 ×4, `0x8C` u32 ×4 (joint in low 12 bits), `0x00` sized by stride |
| 12 | Colour 1 | `0x26` |

Normal (slot 2, first u32 per vertex): if bit 31 is set, bits 0–9 and 10–19 are an octahedral pair
(`v / 511.5 − 1`). If bit 31 is clear, there is no stored normal and Vanta rebuilds it from faces.
Tangent (second u32 when the stride is 8): bits 20–29 are an angle around the normal in a Duff
orthonormal basis (`× 2π / 1023`), bit 30 is the bitangent sign. **Provisional** for the tangent sign
convention.

### Meshlet index buffer (gfx)

| Offset | Type | Meaning |
|---|---|---|
| +0x00 | u32 | Low 16 bits: meshlet count M |
| +0x04 | i32 | Primitive count P |
| +0x08 | i32 | Remap count R |
| +0x0C | 16 B × M | Meshlet entries; the u32 at entry+4 holds vertex start (low 16) and primitive start (high 16), which wrap at 65536 |
| then | u32 × P | Primitives: three 7-bit local indices (bits 0–6, 7–13, 14–20), meshlet index in bits 21–31 |
| then | u16 × R | Remap from meshlet-local to mesh vertex index |

With more than 2048 meshlets the 11-bit meshlet index wraps, so Vanta walks each meshlet's primitive
range instead. Triangle winding is not consistent with the stored normals, so Vanta flips triangles
whose face normal disagrees with them (**Provisional**: rule from SixNG).

### Skeleton

| Offset | Type | Meaning |
|---|---|---|
| +0x28 | ptr | Bone records, 0x50 bytes each |
| +0x30 | ptr | Inverse bind matrices, 64 bytes each (3×4 used) |
| +0x40 | ptr | Parent index per bone (i16; the root is −1) |
| +0x6C | u16 | Bone count |

Bone record: +0x00 quaternion (x, y, z, w), +0x10 position, +0x1C u32 name hash, +0x20 scale, +0x30
pointer to name string, +0x4A u16 tag. For fragments, the skeleton hangs off the fragment's drawable
at +0x18, and the fragment name is the string pointed to by sys+0xA8.

## Encoder

**Provisional.** `Gta6DrawableEncoder` writes the layout above (quantized positions with the shortest
axis as the 16-bit component, octahedral normals with Duff tangents, s16 or f32 UVs, RGBA8 colours,
meshlets of up to 64 vertices and 126 primitives). No test in the repository decodes its output and
compares it. Vanta has no RPF writer, so encoded drawables cannot be put back into the game.

## Not decoded yet

- Model mask byte, the shader group fields other than array and count, and drawable fields between
  +0x18 and +0x50: **Unknown**.
- Vertex streams in slots 5, 10, 11 and 13 to 22.
- Curtain bindings (slot 8, format `0x8C`, 16 bytes) are read only for the cloth preview. **Provisional**.
- Impostor and lightmap-overlay shaders are skipped by the viewer.

## Credits

Layout rules cite SixNG `drawable.rs` (meshlets, normal validity, dictionary members, contiguous LOD
entries, skin formats, bone palettes). The vertex block and skeleton decoders are Vanta's own code,
checked against SixNG output where the tests say so.
