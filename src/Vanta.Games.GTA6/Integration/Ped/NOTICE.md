# NOTICE

Partes deste codigo sao portadas do SixNG (GPL-3.0-only, https://github.com/holdmysocks/SixNG), copia local em
`tools\SixNG` (commit `9a248114`). O modulo Vanta.Games.GTA6 e tratado como GPL-3.0 (decisao do projeto), entao a porta e permitida.
Direitos autorais do codigo original: os autores do SixNG. As funcoes portadas mantem a estrutura do Rust para facilitar a comparacao.

| Arquivo C# | Origem (crates/sixng-core/src) |
|---|---|
| `HairGen.cs` | `hairgen.rs` (pick, seed_bary, Draws, variant, length, grow) |
| `Groom.cs` | `groom.rs` (parse, Style, Groom::coat, width_at, stored_strands, roots_in_box, category) |
| `HeadDelta.cs` | `headdelta.rs` (is_delta, decode, offsets) |
| `PedResource.cs` | `resource.rs` (Resource::load, read_sys, sys_off, gfx_off) |
| `Meta7a.cs` | `meta7a.rs` (Meta::parse, objects, ptr, value, object, field_name) e `pso.rs` (parse) |
| `DerivedExactNames.cs` | listas `DERIVED_EXACT` e `DERIVED` de `names.rs` (gerado por script; so nomes de campo) |
| `TexUsers.cs` | `texusers.rs` (TexUsers::load, users) |
| `Wardrobe.cs` | `wardrobe.rs` (variations, chain_tint, mask_has, pick, pick_for, prefixes, variation_lists) |
| `PedTint.cs` | `pedtint.rs` (resolve, parse_spec, Palette, bake, COLOUR_WORDS) e `gfx10.rs` (layout SW_4KB_S, texel de 4 bytes) |
| `PedPalettes.cs` | `pedtint.rs::palettes` e `texture.rs` (plausible, find_textures) |
| `PedLook.cs` | `pedlook.rs` (look_row, choose, slot_of, item_word, dressed_first, AssetDrawables) e `outfit.rs` (slot, slot_word, outfit_prefix) |
| `MatLib.cs` | `matlib.rs` (Record, Library, colour/layers/surface/tile, stops, rgba) |

Montagem nativa de ped (lida no commit `cee1b17a` do SixNG master):

| Arquivo C# | Origem |
|---|---|
| `PedAssembly.cs` | `outfit.rs` (merge_skeletons, rank_entries_lods) e `export.rs` (ped_skin: ossos proprios presos ao osso mestre) |
| `PedOwnBones.cs` | `drawable.rs` (scan_skeletons / find_skeletons: arrays de ossos proprios da parte) |
| `PedSources.cs` | `pedskel.rs` (source_for: corpo mestre por fit) e `hairlink.rs` (escolha do link por GUID/fit/placeholder) |
| `HairGlb.cs` | `gltf.rs` (strands_glb: linhas por peca, atributos `_WIDTH`/`_CLUMP`/`_VARIANT`) |
| `PedCatalog.cs` | `outfit.rs` (outfit_prefix: prefixos de bibliotecas compartilhadas); agrupamento e busca sao do Vanta |
| `PedHides.cs` | `pedlook.rs` (hidden_masks_for_lod_split, cull_twins) e `outfit.rs` (corte de triangulos por regiao: cai so com os 3 vertices escondidos, byte 0 vs mascaras cruzadas, byte 1 vs proprias) |
| `Gta6DrawableDecoder.cs` (`Regions`) | `drawable.rs` (stream 13 `_REGION`, formato RGBA8) |
| `HairPresets.cs` | `hairtone.rs` (Table::add, variants, ramp, display) e `hairexport.rs` (slot_colour, categorias por slot) |
| `HairGlb.cs` (`ApplyColour`, `COLOR_0`) | `hairexport.rs` (cor por fio a partir do preset do slot) |

## Nao portado
`Colliders` e `Shell` do groom (regras de exibicao), o resto de `hairexport.rs`, as rampas de `hair_tables.json` e a mistura de ruido de `hairtone.rs`,
o refinamento de rivais de `hairlink.rs`, `Models::build` de `pedlook.rs` (monta `ped_models.json`), `look_by_alias`/`look_by_head_shape`,
`matlib::Index` (armas), `headdelta::run` (casa delta com cabeca), `pedset.rs`, `partskin.rs` (pele por parte), `cull_footwear_masks`,
`hide_inserts`/CoverGrid e as sub-camadas de `outfit.rs`, forma/escala do corpo.

## Dados
Os testes e `PedIntegration` leem indices que o SixNG gera da instalacao do usuario (`work\index\*.json`, `texture_users.jsonl.gz`) e
`export\sixng_dumps\ped_ref`. Sao dados derivados do jogo: nao distribuir.
