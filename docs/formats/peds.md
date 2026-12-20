# Peds: grooms, head deltas, wardrobe, tints, material library

## Purpose

A ped (character) is assembled from many resources: skinned drawables for each body part and garment
(see [drawables.md](drawables.md)), hair and fur grooms, head identity deltas, a wardrobe that lists
variations and outfits, tint palettes, and a layered material library. Vanta ports the readers for these
as library code. No viewer uses them yet; native peds render only as static skinned drawables.

## Where in Vanta

| Path | Role |
|---|---|
| `src/Vanta.Games.GTA6/Integration/Ped/Groom.cs`, `HairGen.cs` | Groom reader and the strand growth arithmetic |
| `src/Vanta.Games.GTA6/Integration/Ped/HeadDelta.cs` | Head identity deltas |
| `src/Vanta.Games.GTA6/Integration/Ped/Wardrobe.cs`, `PedLook.cs` | Wardrobe variations and outfit choice (meta based) |
| `src/Vanta.Games.GTA6/Integration/Ped/PedTint.cs`, `PedPalettes.cs` | Tint palettes and tint resolution |
| `src/Vanta.Games.GTA6/Integration/Ped/MatLib.cs` | Layered material library (meta based) |
| `src/Vanta.Games.GTA6/Integration/Ped/TexUsers.cs` | Texture-to-material index (external) |

## Structure as Vanta reads it

Evidence for this page: **Verified** where a test compares with SixNG on real files: `GroomTests`
(strand counts, roots and bone hashes), `HeadDeltaTests`, `WardrobeTests`, `PedLookTests` (every outfit
of one player character), `MatLibTests` (colours, surfaces and tiles of every preset) and
`PaletteTests` (layout check only, see below).

### Groom (hair, beard, brows, lashes)

Identified by kind byte 3 at sys+0x1A and a tag at sys+0x1C. sys+0x70 points to a buffer descriptor
whose +0x18 is the gfx pointer to the groom data. Offsets below are relative to that gfx base unless
they say sys.

| Offset | Meaning |
|---|---|
| +0x58 / +0x5A / +0x5C | u16 guide strand count S, u16 root triangle count T, u32 points per strand K |
| +0x30 + 4i | Section offsets B0 to B6 |
| B5 | S × K points: four half floats each (x, y, z, w) |
| B4 | T root triangles: three u16 guide indices |
| B6 | Four bytes per root triangle (strand counts per population) |
| B0 | S half-float guide lengths |
| +0x08 | Offset to S root UVs (two half floats) |
| +0x00, +0x04, +0x0C, +0x24 | Offsets to per-strand 4-byte records (corners, guide triangle, pick steps, twist) |
| +0x20 | Offset to up to four strand style records (two half-float pairs, then u32 samples) |
| +0x60, +0x7C | Length variation (two half floats), seed (u32) |
| sys+0x98 / sys+0xA0 | Bone count / pointer to bone hashes |
| sys+0x30, +0x40 | Root box min / max; sys+0x50, +0x60 group box |
| sys+0xF0 | Strand width (half float) |
| sys+0x110 | 16-byte taper profile |
| sys+0x12A..+0x12D | Clump scale (two u8), tint weight (u8), clump type (u8) |

The meaning of the per-strand records and style samples is **Provisional** (SixNG's interpretation).
`HairGen` reproduces how the game grows strands between guides. Its arithmetic matches SixNG's test
vectors.

### Head identity delta

A small unnamed resource with a fixed-size system page (`HeadDelta.IsDelta` checks a sys pointer at
+0x10, a u32 at +0x80 and a gfx pointer at +0x88). sys+0x58 holds the joaat of the base head's name.
In gfx: +0x04 base (f32 ×3), +0x10 step (f32 ×3), then V u64 deltas from +0x20, quantized like
drawable positions (24, 24 and 16 bits). Head vertex = base-head vertex + delta.

### Wardrobe, outfits and material library

These are meta resources ([pso-meta.md](pso-meta.md)). Vanta reads named fields through `Meta7a` and
the field names in `DerivedExactNames.cs`: variations, items, tints (three tint rows, 255 = off or
inherit), hide masks (bit n−1 for region n) and colour tags. The material library holds base materials
and presets with colours packed as `0xAABBGGRR`, tint mask layers, metalness and roughness, and tile
surfaces. **Verified** for the fields the tests compare. Field meanings are SixNG's.

### Tint palettes

64 × 256 RGBA8 sRGB textures with one mip, in the `SW_4KB_S` layout with 4-byte texels (32 × 32 texel
blocks of 4 KiB, laid out in rows). Each row is a dark-to-light ramp. A garment's tone map (green
channel) picks the position along the selected row. **Provisional**: `PaletteTests` checks only that
the decoded rows are smooth ramps, not values against a reference.

## Not decoded yet

- Groom colliders and display shells, hair-to-groom links, strand colour.
- Head deltas: matching a delta to its head mesh is not ported (it depends on SixNG's mesh index).
- Full ped assembly (outfit GLB with skeleton), ped sets and part skins. The Blender ped export calls
  the external `sixng` executable instead.
- Several helpers read indexes that SixNG generates (`ped_models.json`, `asset_drawables.json`,
  `texture_users.jsonl.gz`). Those are derived from a game installation and are not distributed.

## Credits

All files in `Integration/Ped/` are ports of SixNG (`groom.rs`, `hairgen.rs`, `headdelta.rs`,
`wardrobe.rs`, `pedlook.rs`, `outfit.rs`, `pedtint.rs`, `gfx10.rs`, `matlib.rs`, `texusers.rs`,
`resource.rs`, `meta7a.rs`); see `Integration/Ped/NOTICE.md`.
