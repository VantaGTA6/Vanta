# Compiled scripts and RBF0 binary XML

## Scripts (`.zscript`, RPF9 resource type 89)

Implemented in `src/Vanta.Games.GTA6/Integration/Script/`: module reader, opcode table, listing and decompiler.
`ScriptTables.cs` locates the user's tables, `Gta6ScriptNatives.Catalog.cs` reads natives catalogs in JSON
(`hash`/`name`/`rva`) from the user's disk, and `Gta6ScriptReport.cs` produces the header, strings and natives
report plus a decompile summary.

- Opcode names are descriptive names chosen for readability (the game has none) and some are guesses.
- The game's archives store scripts encrypted and Vanta does not decrypt archives, so scripts are read only where
  their bytes are readable (unprotected entries, or copies extracted by another tool).
- No game scripts, names or tables are included; the tests build a synthetic module.

## RBF0 binary XML

`src/Vanta.Games.GTA6/Integration/Meta/RbfFile.cs` reads RBF0 binary XML (the GTA V layout and GTA VI's variant
with 64-bit scalars) into XML text. It is read-only: there is no XML-to-RBF writer. The tests build their own
RBF0 files.
