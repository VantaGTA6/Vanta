# PSO and meta: self-describing metadata

## Purpose

Game configuration and data tables (wardrobes, material libraries, street graphs, map data, tuning) are
stored as self-describing binary metadata: a schema of structs, fields and enums plus blocks of
instances. Vanta reads two containers for this, and plain XML:

- **PSIN PSO**: a chunked file with big-endian section sizes. `Gta6PsoDecoder` converts it to XML for
  the Explorer's meta view.
- **Meta resources (type 0x7a)**: the same schema stored as a resource with sys/gfx segments. `Meta7a`
  reads them into JSON-like objects for the ped, material-library and street-graph readers.

## Where in Vanta

| Path | Role |
|---|---|
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6PsoDecoder.cs` | `ParsePso`, `ToXml`, `DecodeToXml` |
| `src/Vanta.Games.GTA6/Integration/Ped/Meta7a.cs` | `Meta7a.Parse`, `Objects`, `Object`, `ScalarsByHash` |
| `src/Vanta.Games.GTA6/Integration/Ped/DerivedExactNames.cs` | Field names used to label hashes |
| `tools/gta6/meta.py` | Python mirror of the PSIN decoder |

## Structure as Vanta reads it

### PSIN PSO file

**Provisional.** The decoder runs in the Explorer, but no test checks its output.

The file is a sequence of sections: a 4-byte ASCII tag, then a **big-endian** u32 section size that
includes the 8-byte header. Vanta uses `PSIN`, `LSCH`, `LENM`, `LRSC` and `CHKS`, and requires `PSIN`,
`LSCH` and `LRSC`. `LSNS` and `LGID` are skipped.

| Section | Layout as read |
|---|---|
| `LRSC` | +0x08 `"0DRP"`, +0x0C u32 version, +0x18 u32 root block id (1-based), +0x40 u16 struct count, +0x42 u16 enum count, +0x44 u32 block count |
| `LSCH` | Struct headers, 32 bytes each: +0x00 type hash, +0x04 name hash, +0x08 u16 flags, +0x18 u32 size, +0x1E u16 field count. Then all field descriptors, 16 bytes each: name hash, u32 offset, u8 data type, u8 subtype, u16 reference index, u32 reference hash |
| `LENM` | Enum headers, 24 bytes each: +0x00 enum hash, +0x10 u64 count. Then entries, 16 bytes each: u32 value hash, i64 value at +0x08 |
| `PSIN` | Block descriptors, 16 bytes each (type hash, u32 length). Then `0x70` padding bytes, then block payloads, each padded to 16 bytes |
| `CHKS` | u32 checksum at +0x0C (read, not verified) |

Pointers inside blocks: block id = `raw & 0xFFFF` (1-based), offset = `(raw >> 20) & 0xFFFFF`.

### Meta resource (type 0x7a)

**Verified** through its users: the wardrobe, material-library, ped-look and street-graph tests compare
their results with SixNG on real files (`WardrobeTests`, `MatLibTests`, `PedLookTests`, `PathsTests`).

sys+0x10 holds `"0DRP"` followed by the type byte `0x7a`. Gfx is appended to sys (aligned to 16)
because instance blocks can live in gfx.

| Offset | Type | Meaning |
|---|---|---|
| +0x28 | ptr | Struct table, 32 bytes per struct: +0x00 hash, +0x10 member pointer, +0x18 u32 size, +0x1E u16 member count |
| +0x38 | ptr | Block table, 16 bytes per block: u32 struct hash, u32 size, pointer to data |
| +0x48 | u16 | Struct count |
| +0x4C | u16 | Block count |

Members are 16 bytes: u32 name hash, u32 offset, u8 type, u8 subtype, u16 reference (index of the
element member for arrays), u32 extra (struct hash for embedded structs and pointers).

Pool references: block index = `v & 0xFFF` (1-based), offset = `v >> 20`. Values that are not a valid
pool reference are tried as plain sys or gfx pointers.

Text tables use the same resource header and block table; see [text-tables.md](text-tables.md).

### Data type codes

Both readers use these type codes. **Verified** for the types the tests above reach, otherwise
**Provisional**.

| Code | Meaning as read |
|---|---|
| `0x01` | bool (u8) |
| `0x05` | embedded struct (reference hash = struct) |
| `0x07` | pointer to struct |
| `0x08` / `0x17` | 64-bit value (`0x08` in `Meta7a`, `0x17` in the PSO decoder) |
| `0x42`, `0x44`, `0x4F` | String pointer in the PSO decoder. `Meta7a` reads `0x4F` as a 64-bit value |
| `0x10` / `0x11` | s8 / u8 |
| `0x12` / `0x13` | s16 / u16 |
| `0x14` / `0x15` | s32 / u32 |
| `0x21` | f32 |
| `0x31` to `0x34` | Vectors, 16 bytes per element. `0x33` has 3 floats and `0x34` has 4. The readers disagree on `0x31` (PSO: 3, `Meta7a`: 4). **Provisional** |
| `0x4A` | 32-bit name hash |
| `0x52` | array: pointer, u16 count at +0x08 |
| `0x5C` | array: u32 count, u32 capacity, pointer at +0x08 |
| `0x60`, `0x62` | enum (u8 / s32), resolved through `LENM` |
| `0x63` to `0x65` | flags (u32) |
| `0x71` | map: pointer at +0x08, u16 count at +0x10 |

### Plain XML

Many files (timecycle, water, weather, content change sets) are UTF-8 XML, sometimes several documents
glued in one entry. `Gta6PsoDecoder.IsXml` and the timecycle reader detect them by a leading `<` (after
an optional BOM and whitespace).

## Not decoded yet

- `LSNS`, `LGID` sections and the struct header fields between +0x0A and +0x18: **Unknown**.
- Fixed arrays, and any type code not in the table (the XML output marks them `rawType`).
- Map placement and archetype meta are not decoded by Vanta; see [map-placements.md](map-placements.md).
- Name resolution depends on the external dictionary ([names-hashes.md](names-hashes.md)).

## Credits

`Meta7a.cs` is a port of SixNG `meta7a.rs` and `pso.rs`. `Gta6PsoDecoder` is Vanta's own code.
