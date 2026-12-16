# NOTICE

Partes deste codigo seguem o SixNG (GPL-3.0), commit `9a248114`.
O modulo Vanta.Games.GTA6 e tratado como GPL (decisao do projeto), entao a porta e permitida.

Esta feature so le os dumps que o SixNG gera. Nao ha porta de decodificacao dos recursos 0x7a do jogo.

- `MapDump.cs` / `MapModels.cs`: formatos de `sixng placements` (`placements/<archive>/<offset>.json`, `index.jsonl`, `batches.jsonl`, `batch_props.bin`, `batch_grass.bin`), `sixng interiors` (`interiors.jsonl`), `sixng lod-links` (`archetype_lod.jsonl`, `lod_parents.jsonl`) e `sixng sector-grid` (`sector_grid.json`). Semantica dos campos: `sixng-core/src/export.rs` (`export_batches`, layout binario de 44 B e 20 B), `batches.rs`, `lodlinks.rs`, `interiorents.rs`, `sectorgrid.rs`.
- Regra da grade: `cell = floor(mundo / cell_m)`, `cell_m` medido pelo SixNG (60 m para a grade do mundo; 512 m e 1024 m para as grossas), nao gravado no jogo.
- Os dumps (JSON/bin) saem da instalacao do usuario. Nao os inclua em pacote distribuido.
