# Water

## Purpose

Water data has three parts: grid descriptions and ocean or shore settings in XML (for example in
`common.rpf`), tiled textures (fog, height, shoreline) placed on those grids, and `water_*` timecycle
variables. Vanta reads the grids, settings and keys, and builds a water mask for its preview ocean
from a heightmap.

## Where in Vanta

| Path | Role |
|---|---|
| `src/Vanta.Games.GTA6/Integration/Water/WaterGrid.cs` | `GridAtlasInfo` grids, cell geometry, string-order rule, height and shore helpers |
| `src/Vanta.Games.GTA6/Integration/Water/WaterData.cs` | Finds grid and settings documents, collects `water_*` timecycle keys, places tiles by cell |
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6/Gta6WaterMaskBuilder.cs` | Builds water patches from a height texture or a terrain heightmap |

## Structure as Vanta reads it

### Grids (`GridAtlasInfo` XML)

**Verified** (`WaterTests`: grids, settings and timecycle water keys match SixNG's output. Every cell
box of one grid matches SixNG's cell list. Synthetic tests cover the grid geometry).

| Element | Meaning |
|---|---|
| `clientSystemName` | Which system uses the grid |
| `tileTextureNamePrefix`, `tileTextureNameSuffix`, `globalFallbackTextureName` | Tile texture naming and the fallback texture |
| `origin@x`, `origin@y` | **Centre** of the grid box |
| `width@value`, `height@value` | Box size in metres |
| `tileSize@value` | Cell size in metres |
| `streamRadius@value` | Optional |

Columns = width / tile size, rows = height / tile size (rounded). Cell n = row × columns + column,
counted from the north-west corner (row 0 is the northern edge).

### Settings and keys

Documents with these roots are kept as generic JSON: `OceanSimPresets`, `OceanWaveCalmingCurves`,
`PatchConstants`, `ShoreWavePlacementData`, `EnvironmentalWaterDisturbManager`. Timecycle keys are
every variable whose name starts with `water_`, taken from weather cycles and modifiers
([timecycle.md](timecycle.md)). **Verified**.

### Placing tiles on cells

**Provisional.** The archive stores tiles in name order, so their cells appear in decimal *string*
order ("1000" < "1001" < ... < "800"). For a layer whose tiles cover a contiguous range of cells, tile
*i* goes to the *i*-th cell of that range in string order. Layers with sparse cells (height,
shoreline) cannot be placed this way, and SixNG places them by pixel comparison, which is not ported.

### Texel helpers

**Provisional** (ported formulas, not checked against pixels in Vanta):

- Height texel (R16_UNORM, v in 0..1): height in metres = `(v − 0.5) × 1600`. 0.5 is sea level.
- Shoreline texel, blue channel: wave group in the top 2 bits. Groups 0 to 2: distance = `(b & 63) / 63`.
  Group 3: flag = bit 5, distance = `(b & 31) / 31`.

### Water mask sources (`Gta6WaterMaskBuilder`)

**Provisional.** Checked visually in the editor only.

1. A height mosaic exported by SixNG (PNG). Vanta's own PNG reader parses IHDR, IDAT and IEND.
2. The global fallback height texture read directly from a resource: one R16 mip in gfx, detiled with
   `SW_4KB_S` (2-byte elements), converted with the height formula above.
3. A whole-world terrain heightmap resource ("MHIU" in the code). Header: u16 width at +0x06, u32 height
   at +0x08, f32 min X and Y at +0x0C and +0x10, f32 max X and Y at +0x18 and +0x1C, u32 data size at
   +0x24, u8 fill value at +0x28. Then from +0x2C one 8-byte row record per row: u16 first column,
   u16 count, i32 data offset. One byte per stored cell follows. Row 0 is the southern edge. Cells
   outside a row's run hold the fill value. Vanta treats a cell as water when its byte is at or below
   the fill value. That interpretation is **Provisional**.

## Not decoded yet

- Tile pixels of the fog (BC6H), height (R16) and shoreline (B8G8R8A8) layers in their dictionaries.
  Tile placement for sparse layers.
- Any water geometry the game stores itself (quads, rivers). Vanta's patches are built from the masks
  above.
- The meaning of the terrain heightmap byte values beyond the water test.

## Credits

`WaterGrid.cs` and `WaterData.cs` are ports of SixNG `water.rs`; see `Integration/World/NOTICE.md`.
`Gta6WaterMaskBuilder.cs` is Vanta's own code.
