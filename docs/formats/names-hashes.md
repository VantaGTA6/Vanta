# Name hashes

## Purpose

GTA VI stores names as hashes almost everywhere: shader effects and parameters, meta struct and field
names, bone names, text labels, archetypes and file ids. Vanta computes the same hashes so it can match
names from an external dictionary to the values it reads.

## Where in Vanta

| Path | Role |
|---|---|
| `src/Vanta.Games.GTA6/Integration/Names/NameHash.cs` | `Joaat`, `JoaatExact`, `Murmur3X64_128`, `AssetId` |
| `src/Vanta.Games.GTA6/Integration/Names/NameDictionary.cs` | Loads a `names.json` dictionary and resolves hashes by context |
| `src/Vanta.Games.GTA6/Integration/Ped/DerivedExactNames.cs` | Field-name list ported from SixNG (names only, used for meta field names) |

## Hash functions

### joaat (32-bit)

**Verified** (`NamesTests`: public test vectors, and every key of the external dictionary equals the
joaat of its name; `AnimTests` checks that skeleton bone hashes are the joaat of the bone names).

- Jenkins one-at-a-time over the ASCII bytes of the **lowercase** name (`Joaat`).
- `JoaatExact` skips the lowercase step. Some meta field names are hashed with their capitals.

Where Vanta uses it:

| Value | Where |
|---|---|
| Shader effect hash, shader parameter hash | Shader records in drawables, see [materials-shaders.md](materials-shaders.md) |
| Bone name hash | Skeleton bone records, model bone palettes |
| Meta struct, field and enum hashes | [pso-meta.md](pso-meta.md) |
| Text label hash | [text-tables.md](text-tables.md) |
| Archetype hash | Map entities (from external dumps) |

### 64-bit asset id

**Verified** (`NamesTests` against SixNG's own test vectors).

`AssetId(name)` is the low 64 bits (h1) of MurmurHash3 x64-128 with seed 0, over the ASCII bytes of the
lowercase name. It is used as a 64-bit file or asset id.

### Texture hashes

**Provisional.** Texture stores index textures by a 64-bit hash (see [textures.md](textures.md)), and
shader sampler slots refer to textures by the same 64-bit value. Vanta matches the values to each
other but does not derive them from names.

## Name dictionary format (external)

`NameDictionary` reads a JSON file of the form
`{"names": {"<hex8>": [[name, source], ...]}, "exact": {...}}`. "names" is keyed by the lowercase joaat
and "exact" by `JoaatExact`. Lookup prefers sources in an order that depends on the context (field,
parameter, and so on). SixNG produces this file. It is derived from a game installation, so Vanta does
not ship it.

## Not decoded yet

- Hash to name resolution has no source inside Vanta. Without the external dictionary, the Explorer
  shows hex hashes.
- How texture hashes are derived: **Unknown**.

## Credits

`joaat`, `joaat_exact`, `asset_id` and the dictionary format are ported from SixNG (`meta7a.rs`,
`names.rs`); see `Integration/Names/NOTICE.md`. joaat and MurmurHash3 are public algorithms.
