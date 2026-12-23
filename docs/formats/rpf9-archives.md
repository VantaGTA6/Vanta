# RPF9 archives (`*.rpf`)

## Purpose

RPF9 is the container for almost all game data: resources (drawables, fragments, clip dictionaries,
meta), plain files (XML) and nested archives. Vanta opens RPF9 read-only to find and extract payloads.

## Where in Vanta

| Path | Role |
|---|---|
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6.RPF9/Rpf9File.cs` | `Rpf9File`: magic check, payload carving, resource loading, RDS5 texture stores |
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6.RPF9/Rpf9Entries.cs` | `Rpf9FileEntry`, `Rpf9DirectoryEntry` |
| `src/Vanta.Games.GTA6/Vanta.Games.GTA6.RPF9/Rpf9FileManager.cs` | Archive manager used by the Explorer |
| `src/Vanta.Games.GTA6/Integration/Toc/JsonTocProvider.cs`, `TocModels.cs` | Reads an optional archive listing (`toc_*.json`) from an imported dumps folder |
| `src/Vanta.Games.GTA6/Integration/Index/` | Builds Vanta's own index of each archive by carving the zlib streams |
| `tools/gta6/rpf9.py` | Python mirror (magic, resource chunks, texture stores) |

## Structure as Vanta reads it

### Magic

**Verified** (every archive-based test opens archives through `Rpf9File`).

| Offset | Type | Meaning |
|---|---|---|
| +0x00 | u32 | `"RPF9"` (`0x52504639`). The value `"RDS5"` selects the texture store reader instead; see [textures.md](textures.md). |

Vanta reads more header words into `Rpf9File` properties for display only. They are not documented
here because their meaning was not established from game files.

### Table of contents

The archive's table of contents is encrypted and Vanta does not decrypt it. The exact file listing
(`toc_*.json`) therefore comes only from an optional imported dumps folder. Without it, Vanta builds its
own index by carving the zlib streams (`src/Vanta.Games.GTA6/Integration/Index`).

`Rpf9File.TocProvider` (`IRpf9TocProvider`) is the hook. `JsonTocProvider` fills the tree from an
imported listing when one is present. Without it the Explorer and the text, timecycle, water and animation
features use the carved index.

### Fallback: zlib payload carving

**Provisional** (Vanta behaviour, not a format rule). Regression test: `TocTests` in
`src/Vanta.Games.GTA6.Integration.Tests/Toc/`.

Without a TOC provider, `Rpf9File.CarveZlibPayloads` scans the archive for payloads:

- The scan starts at a 4 KiB boundary after the header section and looks at most at the first 64 MiB.
- Candidates are zlib streams (`78 9C` or `78 DA`) at 16-byte boundaries.
- The end of a stream is found by searching for its big-endian Adler-32 trailer, because .NET's
  `ZLibStream` reads ahead.
- The type of each payload is guessed from its first decompressed bytes: `<?` or a BOM followed by `<`
  means XML, `PSIN` means PSO, `RBF0` means RBF, and a high nibble of 5 in byte 11 means a resource.
- The scan stops after 256 payloads.

This finds only a small part of each archive. It is a diagnostic fallback, not a directory.

### Stored payloads

**Verified** (all decoder golden tests read payloads this way).

- File and resource payloads are zlib streams aligned to 16 bytes. A large resource is a chain of
  such streams, sometimes with raw (uncompressed) 64 KiB chunks between them. See
  [resources.md](resources.md).
- `Rpf9File.ExtractFile` inflates a single zlib payload for plain files.

### Texture stores and nested archives

`*.ttpf` files start with `"RDS5"` and are texture stores, not RPF9; see [textures.md](textures.md).
Nested archives appear in the external listing with their own base offset (`TocTable.Base`). Vanta adds
that base to entry offsets and does not parse nested headers itself.

## Not decoded yet

- The TOC (see above), so file names, sizes and flags come only from an imported listing, when one exists.
- The meaning of the other header fields.
- Writing: `Rpf9FileManager` throws `NotSupportedException` for create, rename, delete and defragment.
  Vanta cannot repack an archive or write edits back into the game.
- Entries that the listing marks as protected are skipped by the features that read them.
