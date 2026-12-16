# NOTICE

Partes deste codigo sao portadas do SixNG (GPL-3.0), commit `9a248114`.
O modulo Vanta.Games.GTA6 e tratado como GPL (decisao do projeto), entao a porta e permitida.

Arquivos em `Integration\Text\`, `Integration\Timecycle\` e `Integration\Water\` (todos em `tools/SixNG/crates/sixng-core/src/`):

- `Text\TextTable.cs`: `text.rs` (`is_text_table`, `parse`, `plain`, layout dos blocos 0xa8478889 / 0x101 / 0x10).
- `Text\TextCatalog.cs`: `text.rs` (`read_all`: candidatos 0x7a, tabelas em ordem de offset). A leitura dos bytes reaproveita `Integration\Anim\ClipDictionaryLoader`.
- `Timecycle\XmlReader.cs`: `timecycle.rs` (`Node`, `parse_xml`, `parse_xml_all`, `numbers`, `to_json`).
- `Timecycle\TimecycleModels.cs`: `timecycle.rs` (`DocKind`, `Modifier`, `Axis`, `Cycle`, `modifiers`, `cycle`, `time_samples`, `Modifier::to_json`, `Cycle::to_json`).
- `Timecycle\TimecycleDecoder.cs`: `timecycle.rs` (`key_tokens`, `fit`, `name_files`, `decode`, `select`).
- `Water\WaterGrid.cs`: `water.rs` (`Grid`: `from_node`, `cols`/`rows`/`cells`, `world_box`, `col_row`, `cell_box`, `cell_at`; `string_order`; `height_m`; `shore_b`; `HEIGHT_ZERO`, `HEIGHT_RANGE_M`).
- `Water\WaterData.cs`: `water.rs` (`xml_docs`, `grids`, `timecycle_keys`, `settings_json`, `SETTINGS_ROOTS`).

Nao portado: de `water.rs`, tudo que decodifica pixels (`decode`, `Image`, `align`, `place`, `seams`, `Layer`, `check_heights`, `check_shore`, `export`) e o parser de dicionarios de textura (`find_dicts`); `daylight.rs` (hora do dia e luz derivada do timecycle), `timecycle::variables`.

