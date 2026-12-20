# NOTICE

Partes deste codigo sao portadas do SixNG (GPL-3.0), commit `9a248114`.
O modulo Vanta.Games.GTA6 e tratado como GPL (decisao do projeto), entao a porta e permitida.

- `NameHash.cs`: `meta7a.rs` (`joaat`, `asset_id`) e `names.rs` (`joaat_exact`), em `tools/SixNG/crates/sixng-core/src/`.
- `NameDictionary.cs`: formato de `names.json` e ordem de fontes de `names.rs` (`Dict`, `order`, `own`).
- `LocalNameCache.cs`: new Vanta code. Method after Lineup (GPL-3.0, `docs/names.md`): names are learned only from the
  user's own game files through Vanta's decoders (AWC name tags proven by their own hash; PSO type/field/enum hashes,
  text label hashes and AWC stream ids as wanted hashes; identifier strings of the same files as candidates). The cache
  (`names.local.json`, default `%LOCALAPPDATA%\Vanta\GTA6`) is local and git-ignored. Third-party name lists
  (Leonida tables, Puyodead1 TSVs, GTA6-StringsDatabase and similar) are never imported.
