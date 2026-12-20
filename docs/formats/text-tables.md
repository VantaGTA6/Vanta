# Text tables

## Purpose

Game text (UI, subtitles, item names, phone, dialogue) is stored in unnamed meta resources, one
copy per language. Each table maps a label hash to a UTF-8 string. Vanta reads them as a library. No
UI uses them yet.

## Where in Vanta

| Path | Role |
|---|---|
| `src/Vanta.Games.GTA6/Integration/Text/TextTable.cs` | `IsTextTable`, `Parse`, `Plain` |
| `src/Vanta.Games.GTA6/Integration/Text/TextCatalog.cs` | Lists candidate resources from the external TOC listing and reads them |
| `src/Vanta.Games.GTA6/Integration/Text/TextIntegration.cs` | Registration in the file manager |

## Structure as Vanta reads it

**Verified** (`TextTests`: for every table, the string count and a SHA-256 over `hash=text` lines in
hash order match SixNG's output, plus sampled strings. Totals over all tables match too. Synthetic
tests cover multi-page blobs and markup stripping).

### Resource header

A meta resource ([pso-meta.md](pso-meta.md)): sys+0x10 is `"0DRP"` followed by `0x7a`. sys+0x38
points to the block table and sys+0x4C holds the u16 block count. Each block entry is 16 bytes: u32
block hash, u32 size, sys pointer to the data. A block whose pointer is outside sys is ignored.

A resource is a text table if it has blocks with all three of these hashes:

| Block hash | Content |
|---|---|
| `0xa8478889` | String references, 16 bytes each. The u64 at +0x08 is `(offset << 20) | block number` (block number counted from 1 in the block table) |
| `0x101` | Hash map of 16-byte slots: u32 label hash, u32 zero, u64 `(index << 24) | 1` |
| `0x10` | String blob: NUL-terminated UTF-8, in pages of up to 1 MiB. Large tables have several `0x10` blocks |

Label hash = joaat of the lowercase label ([names-hashes.md](names-hashes.md)). Invalid UTF-8 bytes
decode to U+FFFD.

### Inline markup

`Plain` strips `~...~` codes. `~n~` and `~sl:...~` become a space, other codes are removed, and
whitespace is collapsed. An unmatched `~` is kept. The meaning of individual codes is **Provisional**.

## Not decoded yet

- Which language a table belongs to: **Unknown** from the resource alone.
- Label names: only hashes are stored. Names need the external dictionary.
- Encrypted entries are not read (none were found among text tables).

## Credits

Ported from SixNG `text.rs` (`is_text_table`, `parse`, `plain`, `read_all`); see
`Integration/World/NOTICE.md`.
