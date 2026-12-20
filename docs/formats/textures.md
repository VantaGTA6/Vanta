# Textures: RDS5/ETPF stores, BCPack and RDNA2 detiling

## Purpose

Most textures live in texture stores (`*.ttpf`, magic `RDS5`) and are referenced from materials by a
64-bit hash. Their pixel data is block-compressed (BCn), may be wrapped in BCPack or zlib, and is
tiled for the console GPU. Vanta turns them into linear DDS files with full mip chains. A few small
textures (tint palettes) are embedded in drawable resources.

## Where in Vanta

| Path | Role |
|---|---|
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6.RPF9/Rpf9File.cs` | `ReadRds5Structure`, `ReadRds5Virtual`, `ExtractEtpfTexture*` |
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6TextureDecoder.cs` | `EtpfTextureInfo`, `ComputeInitialMipCount`, `LookupFormat`, DDS builders |
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6Addrlib.cs` | `Gfx10Layout` (mip placement), `Detile2D`, `SelectScarlettSwizzle` |
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6BcpackDecoder.cs` | BCPack decoder (`bcpack-tables.bin` holds its constant model tables) |
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6.RPF9/EtpfTextureAliases.cs` | `EDUP` hash alias catalog |
| `Gta6DrawableDecoder.ReadEmbeddedTextures`, `Integration/Materials/EmbeddedTextureDescriptors.cs` | Textures embedded in resources |
| `tools/gta6/texture.py`, `addrlib.py`, `bcpack.py`, `rpf9.py` | Python mirror |

## Structure as Vanta reads it

**Verified** for the store, descriptor, layout and detiling path: `TextureGoldenTests` extracts BC7
array slices with their mip chains and compares SHA-256 hashes of the result with SixNG's decoded
output for the same texture.

### RDS5 header and chunk table

| Offset | Type | Meaning |
|---|---|---|
| +0x00 | u32 | `"RDS5"` |
| +0x04 | u32 | Entry count, including the header's own entry at +0x10 |
| +0x08 | u64 | Low 40 bits: size of the virtual address space |
| +0x18 | 8 B × (count − 1) | Chunk entries `{u32 a, u32 b}`. The last one is a terminator. |

Each chunk entry, as `Rpf9File` decodes it:

- file offset = `(a & 0x03FFFFFF) << 8`
- compression mode = `(a >> 26) & 0xF`
- virtual offset = `0x1000 + (b & 0xFFFFF) × 0x4000 + (a >> 30) × 0x1000`
- trailing pad bytes = `b >> 20`

A chunk's compressed length is the distance to the next chunk's file offset minus its pad. Its
decompressed length is the distance to the next chunk's virtual offset. `ReadRds5Virtual` reads any
virtual range by decompressing only the chunks that overlap it.

| Mode | Payload | Evidence |
|---|---|---|
| 0 | Raw | Verified |
| 1, 3, 4, 5, 6, 7 | BCPack for BC1, BC3, BC4, BC5, BC6H, BC7 (8-byte blocks for 1 and 4, otherwise 16) | Provisional per mode (see below) |
| others | zlib | Verified |

### ETPF index

The index starts at `(0x10 + count × 8)` rounded up to 256: `"ETPF"`, u32 version, u32 texture count
N, u32 data size. Then come N 16-byte descriptors, followed by N u64 texture hashes in ascending
order. Descriptor *i* belongs to hash *i*, so descriptors are in hash order, not in data order.

| Descriptor field | Bits | Meaning |
|---|---|---|
| w0 (u32, +0x0) | 0–13 / 14–27 | width − 1 / height − 1 |
| | 28–31 | mip field |
| w1 (u32, +0x4) | 0–11 | format code; the DXGI format is bits 3–9 |
| | 10–19 | array slices − 1 (overlaps the format code bits 10–11 as Vanta reads it) |
| | 20–23 | resource kind (kind 6 is not extracted) |
| | 24–27 | tile mode |
| loc (u64, +0x8) | 0–20 | virtual page: data starts at `page × 0x1000 + 0x1000` |

Mip count (`ComputeInitialMipCount`): tile modes 9 to 12 are cube or multi-copy layouts with
`tile mode − 8` copies and `mip field + tile mode − 9` mips. Tile mode 1 with mip field 1 means one mip.
Otherwise the count is mip field + 1. If the resulting layout size does not equal the virtual gap to the
next texture, Vanta tries every mip count and keeps the only one whose layout size matches the gap
(**Provisional**).

### Format table

`LookupFormat` maps DXGI families to what Vanta writes: BC1, BC2, BC3, BC4, BC5, BC6H (UF16), BC7,
RGBA8, BGRA8, R8, A8, RG8, R16F, R16, RGBA16F, RGBA16, RG16F, R32F and RGB10A2. sRGB and typeless
variants map to the same block layout. Unknown codes fall back to BC1 or BC7 by data size
(**Provisional**). A8 is expanded to RGBA `(255, 255, 255, a)`.

### Tiling (RDNA2 / Gfx10)

- Mips are stored smallest first: the mip tail is at offset 0 and mip 0 comes last (`Gfx10Layout`).
  Array slices and cube copies use the layout's slice and copy strides.
- Swizzle mode: tile mode 0 means `SW_64KB_D`; tile modes 1, 2, 3 and 9 to 12 mean `SW_4KB_S`. If
  the data does not fit, Vanta falls back by size and then to linear (`SelectScarlettSwizzle`).
- `Detile2D` and `UntileMipFromSpan` implement LINEAR, SW_256B_S/D, SW_4KB_S/D and SW_64KB_S/D for thin
  2D surfaces.

### BCPack

**Provisional** per mode. `Gta6BcpackDecoder` decodes rANS-coded BCPack chunks into tiled BCn blocks.
BC7 output matches SixNG in `TextureGoldenTests`, but that test does not assert which chunk compression
was used. A chunk that fails to decode makes Vanta fall back to a smaller mip.

### Embedded textures (inside resources)

**Verified** for one-row tint palettes (`DrawableGoldenTests` checks palettes on real drawables).

`ReadEmbeddedTextures` scans sys in 8-byte steps for texture structs (0x70 bytes): u16 at +0x0E equals
8, a gfx pointer at +0x18, a pointer at +0x30 to a record whose +0x08 is the 64-bit texture hash,
u16 width at +0x38, u16 height at +0x3A, u16 depth at +0x3C, u8 DXGI format at +0x3F, u8 mip count at
+0x42. Only one-row R8G8B8A8 textures (formats 28 and 29) stored linear are decoded. When there are
several mips, mip 0 follows the smaller mips, padded to 4 KiB.

### Alias catalog

**Provisional.** One resource holds `"EDUP"`, an i32 count, then 16-byte records `{u64 alias hash,
u64 target hash}`. Vanta adds an alias only when the target exists and the alias does not.

## Not decoded yet

- Resource kind 6 and the other kind values: **Unknown**.
- Embedded textures other than one-row RGBA8 palettes.
- The ETPF version and data-size fields are read but not interpreted.
- Swizzle modes used by a PC build. `Rpf9File.IsConsoleTiled = false` copies data linearly, untested.

## Credits

- Store, descriptor and mip rules: SixNG (`ttpf.rs`, `gfx10.rs`, `texture.rs`).
- BCPack: VIctory `bcpack.rs` (GPL-3.0-or-later). SixNG uses the `bcpack-rs` crate, whose rANS model
  comes from Microsoft silicon-rans (MIT).
- Addressing: AMD addrlib (MIT), through VIctory `texture.rs` and SixNG `gfx10.rs`.
