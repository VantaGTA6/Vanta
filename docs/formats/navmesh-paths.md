# Navmesh tiles and the street graph

## Purpose

Navmesh tiles describe walkable surfaces for AI pathfinding. They are fixed-size square tiles, the
equivalent of earlier RAGE titles' navmesh files. The street graph (nodes, links and junctions)
describes roads for traffic. Vanta reads both as libraries. The engine has no consumer for them.

## Where in Vanta

| Path | Role |
|---|---|
| `src/Vanta.Games.GTA6/Integration/Ai/NavMesh.cs` | `NavMeshTile.IsNavMesh`, `Decode`, `FlagCounts` |
| `src/Vanta.Games.GTA6/Integration/Ai/PathGraph.cs` | Nodes, link records, resolved links, junctions, flag name tables |
| `src/Vanta.Games.GTA6/Integration/Ai/AiIntegration.cs` | Archive paths and loading by resource offset |

## Navmesh tile

**Verified as a port** (`NavMeshTests`: tiles match a reference that SixNG's code produced on the same
files). It is also checked against invariants that do not depend on SixNG: indices are within the
vertex range, each polygon has 3 to 15 indices, and vertices lie in the tile box. SixNG has no tests of
its own for this format, so a match with SixNG proves the port, not the meaning of every field.

Only sys is read. All pointers are sys pointers.

| Offset | Type | Meaning |
|---|---|---|
| +0x14 | u32 | Format version (must equal `NavMeshTile.Version`) |
| +0x60 | f32 ×3 | Tile size (quantization range) |
| +0x70 | ptr | Paged list of vertices, 6 bytes each |
| +0x80 | ptr | Paged list of indices, u16 each |
| +0x88 | ptr | Edges, 12 bytes each. **Unknown** (not decoded) |
| +0x98 | ptr | Paged list of polygons, 44 bytes each |
| +0xA0 | ptr | Sector tree. Vanta reads only its box: min at +0x00, max at +0x10 |
| +0xC8 | u32 | Area id |

Paged list: +0x08 u32 total count, +0x10 pointer to pages, +0x20 u32 page count. Each page is 16
bytes: data pointer, u32 item count at +0x08. The item counts must add up to the total.

Vertex: three u16 values; position = box min + `(u / 65535) × size` per axis.

Polygon (44 bytes): +0x04 u32 index word (first index = `w >> 4`, count = `w & 15`), +0x18 u32 flags.
Polygons with fewer than 3 indices or out-of-range indices are dropped. Flag bit `0x2000` marks road
surface (**Provisional**: identified visually). Other flags are counted but not named.

## Street graph

**Verified** (`PathsTests`: node and link counts, aggregates, sampled nodes, links and junctions match
SixNG's output. Every link points to an existing node).

The graph lives in two meta resources ([pso-meta.md](pso-meta.md)). Vanta finds node, link and junction
records by their struct type hashes (constants in `PathGraph.cs`).

| Record | Size | Fields as read |
|---|---|---|
| Node | 60 B | +0x00 position (f32 ×3), +0x0C u64 flags (51 bits), +0x14 address `{u16 area, u16 index}` (the key links use), +0x18 spatial key `{u16, u16}` (the key junctions use), +0x20 u32 street name hash (0 = none), +0x24 half-float speed limit (m/s), +0x2A u8 kind, +0x2B u8 road class, +0x2C u8 link count, +0x2D u8 density, +0x38 u32 first link index |
| Link | 20 B | +0x00 target node address `{u16 area, u16 index}`, +0x04 u16 length (m), +0x06 u8 lanes to, +0x07 u8 lanes from, +0x0C u32 flags (11 named bits). The rest is kept raw |
| Junction | 88 B | +0x00 node key, +0x08 entrances (80 B: +0x18 node, +0x46 lane, +0x47 stop, +0x48 yield, +0x08 turn paths), +0x28 phases (24 B: +0x00 duration, +0x08 lights) |
| Turn path | 176 B | +0x78 target node, +0x8C length, +0x90 start, +0x9C end, +0xA8 lane |

Node *i* owns the link records from its first link index up to the next node's first link index.
Arrays use `{u32 count, u32 capacity, u64 pool reference}`. Some flag names were recovered by SixNG;
names in brackets in the code are inferred from geometry. **Provisional** for all flag names.

## Not decoded yet

- Navmesh edges (polygon adjacency), the sector tree contents, and most of each polygon record.
- Unnamed node and link bytes (kept in `Raw`), and the purpose of the junction u32 at +0x38.
- Navmesh export (SixNG's GLB writer is not ported).

## Credits

Ported from SixNG `navmesh.rs` and `paths.rs`; see `Integration/Ai/NOTICE.md`.
