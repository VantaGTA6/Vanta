# Map placements

## Purpose

Map data places archetypes (models) in the world: entities with position, rotation, scale, LOD
parents and flags, plus instanced batches (props, grass), interiors and a sector grid for streaming.
The World Editor needs all of it.

## Where in Vanta

| Path | Role |
|---|---|
| `src/Vanta.Games.GTA6/Integration/Map/MapDump.cs` | Reads the map dump folder |
| `src/Vanta.Games.GTA6/Integration/Map/MapModels.cs` | `MapEntity`, `EntityLod`, `MapFile`, `MapBatch`, `LodParent`, sector grid |
| `src/Vanta.Games.GTA6/Integration/Map/MapStreamer.cs` | Streams entities by sector cell |
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6/GTA6Map.Grass.cs` | Turns grass records into instanced batches |
| `src/Vanta.Games.GTA6/Integration/Map/MapEditProject.cs` | Vanta's own `.vanta-map.json` edit project (not a game format) |

## Structure as Vanta reads it

### Binary map resources

**Unknown** to Vanta. Map placements are meta resources (type 0x7a, see [pso-meta.md](pso-meta.md)),
but Vanta has no decoder for their entity, batch, interior or LOD-link structures. `Meta7a` explicitly
leaves placements out.

### What Vanta reads instead: external dumps

Vanta reads the output of SixNG (`sixng placements`, `interiors`, `lod-links`, `sector-grid`). These
are derived from a game installation and are not distributed. The fields below describe what Vanta
consumes from that output, not the game's binary layout.

| Dump | Content used by Vanta |
|---|---|
| `placements/<archive>/index.jsonl` | One line per map file: id, file, parent, name hash, entity counts, space, bounds |
| `placements/<archive>/<offset>.json` | Entities: archetype hash and resolved name, model id, position, stored and world rotation, XY and Z scale, flags, tint palette row, GUID, LOD info, interior/room/entity-set hashes |
| `batches.jsonl` | Instanced batches with bounds, scale range, first record and count |
| `batch_props.bin` | Prop batch records, 44 bytes each |
| `batch_grass.bin` | Grass records, 20 bytes each: position f32 ×3, normal X and Y as u8 (`v / 255 × 2 − 1`, Z rebuilt), colour u8 ×3, scale u8, AO u8, one pad byte |
| `batch_grass_aux.bin` (optional) | 3 bytes per grass record (u8, u16), kept as source data |
| `interiors.jsonl` | Interior instances with world transform and entity indices |
| `lod_parents.jsonl`, `archetype_lod.jsonl` | LOD parent links and per-archetype LOD distances |
| `sector_grid.json` | Streaming grid. Cell = `floor(world / cell size)`. SixNG measured the cell size; it is not stored in the game |

Conventions: RAGE coordinates, Z up, right-handed, metres. Interior files use interior-local space.
Model ids have the form `<archive>@<hex offset>`, where the offset is the resource offset that
`Rpf9File.LoadResourceSegments` accepts. Evidence: **Verified** that Vanta reads its input
consistently (`MapTests`, `MapBatchRegionsTests`, `GrassBatchBoundsTests`). This says nothing about the
binary format.

## Not decoded yet

- The map, archetype and LOD-link meta resources themselves.
- Occluders, lights, car generators, timecycle boxes and other extensions on entities.
- Writing placements back to the game. Edits are saved only to Vanta's project file or exported as a
  SixM world package (adds only).

## Credits

The dump formats and their field meanings are SixNG's (`export.rs`, `batches.rs`, `lodlinks.rs`,
`interiorents.rs`, `sectorgrid.rs`); see `Integration/Map/NOTICE.md`. `MapStreamer.cs` and the editor are
Vanta's own code.
