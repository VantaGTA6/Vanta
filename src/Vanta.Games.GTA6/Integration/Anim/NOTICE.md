# NOTICE

Partes deste codigo sao portadas do SixNG (GPL-3.0), commit `9a248114`.
O modulo Vanta.Games.GTA6 e tratado como GPL (decisao do projeto), entao a porta e permitida.

- `ClipModels.cs`, `ClipDictionaryParser.cs`, `ClipSampling.cs`: portados de `crates/sixng-core/src/anim.rs`
  (`ClipDictionary::parse`, `animation`, `block`, `class10`, `walk_map`, `join`, `clip_tracks`, `window_keys`, `clip_mover`, `mover_at`, `all_tracks`).
- `ClipDictionaryLoader.cs`: equivale a `dictionary_bytes` / `Resource::load` de `resource.rs` (streams zlib colados), mas le a cadeia a partir do offset do TOC em vez do indice por carving.
- `ClipPlayer.cs`: codigo novo do Vanta (aplica as tracks ao `Gta6DecodedSkeleton`); nao existe no SixNG.

O cabecalho de `anim.rs` diz que contem codigo MIT portado (ver `THIRD_PARTY_NOTICES.md` do SixNG); essa atribuicao continua valendo para este port.
