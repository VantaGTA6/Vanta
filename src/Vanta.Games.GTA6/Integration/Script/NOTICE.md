# NOTICE

Compiled GTA VI scripts (`.zscript`, RPF9 resource type 89). Ported from **OpenSix** (GPL-3.0),
https://github.com/mybugga/OpenSix, commit `609db7b6`, `src/OpenSix.Core/Formats/Gta6/`. Licence text in the
repository `LICENSE`; credits in the repository `NOTICE.md`.

| Vanta file | OpenSix source | Changes |
|---|---|---|
| `Gta6Script.cs` | `Gta6Script.cs` | namespace, usings |
| `Gta6ScriptOpcodes.cs` | `Gta6ScriptOpcodes.cs` | adds `EncodeOperands` (inverse of the decoder, for test scripts) |
| `Gta6ScriptListing.cs` | `Gta6ScriptListing.cs` | namespace, usings |
| `Gta6ScriptDecompiler*.cs`, `Gta6ScriptSyntax.cs` | same names | banner text names Vanta |
| `Gta6ScriptNames.cs` | `Gta6ScriptNames.cs` | falls back to Vanta's name sources (SixNG `names.json`, local learned names), checked by hash |
| `Gta6ScriptNatives.cs` | `Gta6ScriptNatives.cs` | tables are read only from the user's files; the executable reader and its cache are removed |
| `Gta6ScriptBuiltIns.cs` | `Gta6ScriptBuiltIns.cs` (first part) | keeps the .NET member-name list and the table line format only; `FindInExecutable` and the PE reader are not ported |

New Vanta code: `ScriptTables.cs` (where the user's tables live), `Gta6ScriptNatives.Catalog.cs` (reads natives
catalogs in JSON with `hash`/`name`/`rva`, e.g. the Vanta Natives catalog, from the user's disk), `Gta6ScriptReport.cs`
(header/strings/natives report, resource unwrapping, decompile summary).

Notes: opcode names are OpenSix's own descriptive names (the game has none) and some are guesses. The game's archives
store scripts encrypted; Vanta does not decrypt archives, so scripts are read only where their bytes are readable
(unprotected entries, or copies extracted by another tool). No game scripts, names or tables are included; the tests
build a synthetic module.
