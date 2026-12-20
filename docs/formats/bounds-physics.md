# Bounds and physics: phBound, fragment physics, cloth

## Purpose

Collision shapes (`phBound` hierarchies) live in fragments, drawables and standalone bound resources.
Fragments also carry breakable physics (archetype, groups, children, joint limits). Cloth and soft-body
resources hold particle and edge sets. Vanta uses bounds for collision previews in the World Editor and
reads fragment physics and cloth for inspection and local previews.

## Where in Vanta

| Path | Role |
|---|---|
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6BoundsDecoder.cs` | `DecodeBounds`, `Gta6DecodedBound`, conversion to engine colliders |
| `src/Vanta.Games.GTA6/Integration/Physics/FragPhysics.cs` | `FragPhysicsDecoder`: archetype, groups, children, joint limits, drawable bound summary |
| `src/Vanta.Games.GTA6/Integration/Physics/FragTables.cs` | Flag and tuning name tables (with a "confirmed" flag per entry) |
| `src/Vanta.Games.GTA6/Integration/Physics/Cloth.cs` | `ClothDecoder`: cloth sets and box volumes |
| `tools/gta6/bounds.py` | Python mirror of the bound decoder |

## Structure as Vanta reads it

### phBound header (0x70 bytes)

**Verified** for composite and box bounds (`EditableCollisionPreviewTests` decodes a real fragment and
checks child count and types). `PhysicsTests` checks the same header fields against SixNG.

| Offset | Type | Meaning |
|---|---|---|
| +0x00 | u64 ×2 | Zero (Vanta requires this) |
| +0x10 | u8 | Bound type |
| +0x14 | f32 | Bounding sphere radius |
| +0x20 | f32 ×3 | Box max |
| +0x2C | f32 | Margin |
| +0x30 | f32 ×3 | Box min |
| +0x40 | f32 ×3 | Box centre (SixNG: centroid) |
| +0x50 | f32 ×3 | Sphere centre (SixNG: centre of gravity) |
| +0x6C | f32 | `Gta6BoundsDecoder`: mass. `FragPhysics`: volume. **Provisional** |

Bound type codes. **Provisional**: the two decoders disagree.

| Code | `Gta6BoundsDecoder` | `FragPhysics` (from SixNG) |
|---|---|---|
| 0 | sphere | — |
| 1 | — | capsule |
| 2 | capsule (verified on fragments) | unnamed |
| 3 | box | box |
| 4 | geometry | geometry |
| 5 | cylinder | BVH |
| 6 | composite | composite |
| 8 | BVH | disc |
| 9 | cylinder primitive (cloth bounds only) | unnamed |
| 13 | convex, eight corners (cloth bounds only) | unnamed |

Type-specific fields:

- Capsule: +0x74 f32 radius, +0x78 f32 length.
- Composite: +0x70 pointer array of child bounds, +0x78 child matrices (64 bytes each; Vanta clears
  column 3), +0x80 an alternative matrix pointer, +0x88 per-child flags (16 bytes each, read by
  `FragPhysics`), +0x98 u16 max count, +0x9A u16 count.
- Type 13: eight corner points at +0x70, 16-byte stride. Vanta builds six planes from them and rejects
  the bound if they are not convex.
- Type 9: radius = box max X, half length = box max Y. Vanta accepts it only if +0x60 and +0x64 match
  the per-unit-mass inertia of a cylinder.

Entry points in `DecodeBounds`: a standalone bound at sys+0x00, then a fragment's physics LOD group (sys+0x10)
with its bound at +0x20 (also tried at +0x18 and +0x28), then a scan for composites.

### Fragment physics

**Verified** (`PhysicsTests`: field-by-field comparison with SixNG on sample fragments, plus aggregates
over all fragments in an archive, plus synthetic layouts).

Fragment root (sys+0x00): +0x10 archetype, +0x18 main drawable, +0x20 groups (0x70 bytes each), +0x28
children (0x50 bytes each), +0x34 u16 group count, +0x36 u16 child count, +0x60 centre of gravity,
+0x80 bounding sphere (f32 ×4), +0xB8..+0xD8 nine root floats (the first word's bits are root flags).

| Archetype field | Offset |
|---|---|
| kind (u32), name pointer | +0x10, +0x18 |
| bound (composite with child transforms) | +0x20 |
| type flags, include flags (u64 collision layer masks) | +0x28, +0x30 |
| inertia (f32 ×3), mass, inverse mass | +0x40, +0x4C, +0x5C |
| gravity factor, max speed, max angular speed, buoyancy factor | +0x60 to +0x6C |
| damping: six vec3 (linear C, V, V2, angular C, V, V2) | +0x70, 16-byte stride |

| Child field | Offset |
|---|---|
| offset (vec3), inertia (vec3), mass | +0x10, +0x20, +0x2C |
| bound pointer, type flags, include flags | +0x30, +0x38, +0x40 |
| group index (u16), number (u16, 0xFFFF = unused) | +0x48, +0x4A |

Group: +0x00 and +0x04 u32 flag words, +0x08 name hash, +0x10 seven u16 values (bone, one
**Unknown**, first child group, parent, child group count, first child, child end), +0x28 36 half floats of tuning values (only
some are named). Joint limits: drawable+0x90 points to rotation and translation limit lists of 0x30-byte
records (min vec3, max vec3, bone hash at +0x20). A drawable's embedded composite bound is at
root+0xC8.

### Cloth and soft-body volumes

**Verified** (`PhysicsTests`: cloth samples and census against SixNG's reader).

Cloth (kind byte 2 at sys+0x1A): up to two sets, at sys+0x28 and sys+0x2C8. A set is +0x00 particle
pointer, +0x08 u16 particle count, +0x10 edge pointer, +0x18 u16 edge count. Particles are f32 ×4
(x, y, z in model space with Z up, and w, meaning **Unknown**). Edges are 16 bytes: u16 a, u16 b,
f32 rest length, f32 k, u32 flags.

Box volumes (kind byte 5): +0x28 u32 count, +0x30 pointer to 0x90-byte boxes (centre at +0x00,
rotation quaternion at +0x10, half extents at +0x50), +0x3C u32 group count, +0x40 group pointer.

## Not decoded yet

- Geometry and BVH bound contents (vertices, polygons, BVH nodes): **Unknown**. Vanta reads only their
  headers.
- Sphere and cylinder specific fields; type 9 and 13 outside cloth bounds.
- Most of the cloth system page, the particle `w` value, and any simulation parameters.
- Fragment tunable objects and per-group names. They need PSO and LOD-link data that Vanta does not port.
- The regional collision used by the World Editor (`GTA6Map.WorldCollision.cs`, magic `VNC1`) is a
  Vanta-prepared cache, not a game format.

## Credits

`FragPhysics.cs`, `FragTables.cs` and `Cloth.cs` are ports of SixNG `fragphys.rs` and `cloth.rs`. The
flag names come from SixNG's comparison with the game's tuning presets. `Gta6BoundsDecoder` is Vanta's
own code.
