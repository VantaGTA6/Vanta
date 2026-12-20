# Resources: stream chain and sys/gfx segments

## Purpose

Most binary assets (drawables, fragments, clip dictionaries, meta, navmesh tiles, text tables, cloth,
grooms) are stored as resources: a system segment ("sys", CPU structures with pointers) and a
graphics segment ("gfx", vertex, index and texture data). Every decoder in Vanta starts from these two
byte arrays.

## Where in Vanta

| Path | Role |
|---|---|
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6.RPF9/Rpf9File.cs` | `LoadResourceSegments(offset)` returns `(VirtualData, PhysicalData)` |
| `src/Vanta.Games.GTA6/Integration/Ped/PedResource.cs` | `PedResource`: port of SixNG `resource.rs` (`Load`, `SysOff`, `GfxOff`, `U16`/`U32`/`U64`/`F32`) |
| `src/Vanta.Games.GTA6/Integration/Anim/ClipDictionaryLoader.cs` | `ReadResourceBytes`: sys and gfx joined into one buffer |
| `tools/gta6/rpf9.py` | `load_resource_chunks` (Python, different split heuristics) |

## Structure as Vanta reads it

### Stream chain

**Verified** (`DrawableGoldenTests` checks exact sys and gfx lengths for a resource, and all decoder
golden tests depend on this split).

- A resource's stored data begins with 16 zero bytes. Its first zlib stream starts at +0x10, and
  Vanta's resource offsets point there.
- The data is a chain of zlib streams. Each stream starts at a 16-byte boundary after the end of the
  previous one (end = position after the Adler-32 trailer, rounded up to 16).
- Streams usually decompress to 64 KiB. After a 64 KiB stream there can be up to 8 raw, uncompressed
  64 KiB chunks before the next zlib stream. Vanta detects them by finding a zlib header at a 64 KiB
  step.

### Pointers

**Verified.**

Pointers are 64-bit. Bits 28 to 31 select the segment and bits 0 to 27 give the offset inside it:

| High nibble | Segment | Base used in code |
|---|---|---|
| 5 | sys (virtual) | `0x50000000` |
| 6 | gfx (physical) | `0x60000000` |

A pointer is only accepted when the offset is inside the loaded segment (`TryVPtr`, `TryPPtr`,
`SysOff`, `GfxOff`).

### Splitting sys from gfx

| Rule | Evidence |
|---|---|
| The first stream is the start of sys. | Verified |
| sys+0x08 holds a sys pointer (the page map). Sys must extend at least to that offset + 8, so Vanta appends streams until it does. | Verified |
| After that, the next stream is still sys if enough aligned sys pointers in sys point into it (at least two, or one per 64 KiB, or one pointing exactly at its start). | Provisional (heuristic from SixNG `read_sys`) |
| All remaining streams are gfx. A leading stream made only of `0xFF` bytes is padding and is dropped. | Verified (golden test) |
| A stream that decompresses to u64 0 followed by a sys pointer below 16 MiB starts the next resource, so the chain stops there. | Provisional |

`Meta7a.Parse` and `ClipDictionaryLoader` append gfx after sys (aligned to 16) for formats whose
instance data can live in gfx.

### Common sys header bytes

**Provisional.** Several readers test bytes near the start of sys:

| Offset | Type | Used by | Meaning in Vanta |
|---|---|---|---|
| +0x10..+0x14 | 5 bytes | meta, text tables | `"0DRP"` followed by the resource type byte `0x7a` (see [pso-meta.md](pso-meta.md)) |
| +0x1A | u8 | cloth, soft-body volumes, grooms | Kind byte: 2 cloth, 3 groom, 5 box volumes |
| +0x1C | u32 | cloth, grooms | Tag hash that marks soft-body or groom data |

## Not decoded yet

- The page map at sys+0x08 is only used for its target offset. Vanta does not read page sizes or
  counts from it.
- Small uncompressed gfx pages stored after the last zlib stream are not read by `ClipDictionaryLoader`
  or `PedResource`.
- Resource type and version fields in the header, apart from the bytes listed above: **Unknown**.
- The Python loader splits sys and gfx with different markers (a fixed u32 at the start of ped gfx, or
  the vertex block header for world drawables). **Provisional**.

## Credits

The sys/gfx split rules, the raw 64 KiB run limit and the resource reader in `PedResource.cs` come from
SixNG (`resource.rs`, `scan.rs`). Stream-end detection by Adler-32 is Vanta's own code.
