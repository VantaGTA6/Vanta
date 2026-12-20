# Animation clips (crClipDictionary)

## Purpose

Clip dictionaries hold clips (named playback windows) and the animations they play: per-bone rotation
and translation tracks, mover tracks and float tracks, compressed in blocks. Vanta decodes them and can
pose a decoded skeleton.

## Where in Vanta

| Path | Role |
|---|---|
| `src/Vanta.Games.GTA6/Integration/Anim/ClipDictionaryParser.cs` | `IsClipDictionary`, `DictionaryName`, `ClipKeys`, `Parse` |
| `src/Vanta.Games.GTA6/Integration/Anim/ClipModels.cs` | `ClipDictionary`, `Clip`, `Binding`, `Animation`, `AnimTrack`, `TrackKind` |
| `src/Vanta.Games.GTA6/Integration/Anim/ClipSampling.cs` | Joins sections and windows into one timeline, samples tracks and the mover |
| `src/Vanta.Games.GTA6/Integration/Anim/ClipDictionaryLoader.cs` | Reads the resource (sys and gfx joined) and lists dictionaries from the external TOC listing |
| `src/Vanta.Games.GTA6/Integration/Anim/ClipPlayer.cs`, `ClipPlayerAnimator.cs` | Vanta's own code: applies tracks to `Gta6DecodedSkeleton` |

## Structure as Vanta reads it

**Verified** (`AnimTests`: a census of dictionaries whose clip and animation counts match SixNG's, and
a frame-by-frame bit-exact comparison of decoded values with SixNG for several dictionaries, including
facial clips and a clip with no animations. Applying a walk clip to a real ped skeleton passes
plausibility checks).

All pointers are sys pointers ([resources.md](resources.md)).

### String field (16 bytes)

Either a pointer (u64) followed by u16 length and capacity, or, for up to 15 bytes, the text inline
with byte 15 = `0x80 | length`.

### Hash map (atMap)

A bucket array of pointers, with a u16 bucket count stored next to it. Each node is 24 bytes:
u32 key hash, u32, value pointer at +0x08, next-node pointer at +0x10.

### Dictionary

| Offset | Meaning |
|---|---|
| +0x08 | pointer (must be valid) |
| +0x10..+0x37 | zero (used as a signature check) |
| +0x38 | name (string field) |
| +0x48 / +0x50 | clip map: bucket pointer / u16 bucket count |
| +0x70 / +0x78 | array of animation dictionaries / u16 count. Each has a name at +0x38 and an animation map at +0x48 / +0x50 |

### Clip (0x88 bytes)

+0x10 u32 kind, +0x28 name, +0x78 f32 duration. +0x68 points either to a single animation (with
start, end and rate as f32 at +0x90, +0x94, +0x98) or to sections: +0x68 pointer to 0x18-byte section
records and +0x70 u16 section count. A section is `{pointer to windows, u16 count, u16, f32 duration
at +0x10}`. A window is 0x38 bytes: animation pointer at +0x00, f32 start at +0x28, end at +0x2C, rate
at +0x30. Sections play one after another. **Provisional** for the clip kind values.

Cutscene section dictionaries keep their animations in the clip map itself (name at +0x30).

### Animation

+0x24 u16 frame count, +0x28 f32 duration, +0x30 name, +0x50 block pointer array with u16 count at
+0x58, +0x60 track array with u16 count at +0x68. A track is 12 bytes: u32 bone hash, u32 track kind
(joaat of the kind name, such as bone rotation, bone translation and mover translation or rotation),
u32 value type (0 quaternion, 2 vector3, otherwise float). Consecutive blocks share one boundary
frame.

### Block (crAnimSequence)

| Offset | Type | Meaning |
|---|---|---|
| +0x04 | u32 | size after the 0x20 header |
| +0x0C | u32 | data offset: channel descriptors run from +0x20 to +0x20 + this |
| +0x10 | u32 | end of the slot index table (checked) |
| +0x16 | u16 | frame count |
| +0x18 | u16 | bytes per frame (frame data follows the descriptors) |
| +0x1C | u16 | bits per frame |
| +0x1E | u8 | class count, always 11 (checked) |

After the frame data come 11 u16 counts, then a list of u16 slot indices per class, each list padded
to a multiple of 4. Slots are float channels and a track uses four consecutive slots.

| Class | Codec as implemented |
|---|---|
| 0 | static quaternion: descriptor x, y, z as f32 (12 bytes), w rebuilt |
| 1 | static vector3: 12 bytes |
| 2 | static float: 4 bytes |
| 4 | quantized per frame: descriptor `{u32 bits, f32 scale, f32 offset}`; the bits of all class-4 channels add up to the block's bits per frame |
| 5 | quantized through a lookup table: descriptor `{u32 index bits, u32 value bits, u32 table dwords, f32 scale, f32 offset}` followed by the packed table |
| 7 | rebuild a dropped quaternion component (slot & 3), then normalize |
| 8 | normalize a quaternion |
| 10 | second-order curve in 64-frame superblocks; descriptor starts with a u32 dword count |

Descriptors are read in class order 0, 1, 2, 4, 5, 10, and must end exactly at the data offset.
Classes 3, 6 and 9 have counts but no codec in the port: **Unknown**.

## Not decoded yet

- Classes 3, 6 and 9, and the second u32 in each map node.
- Clip tags, properties and events.
- Small uncompressed gfx pages after the last zlib stream are not read.
- UI: the Explorer's animation preview plays only Vanta's own `.vanta-clip.json` files. The game clip
  reader is not connected to it.

## Credits

Ported from SixNG `anim.rs`, which ports the clip decoder of rage9-re (MIT); see
`Integration/Anim/NOTICE.md` and the root `NOTICE.md`. `ClipPlayer.cs` is Vanta's own code.
