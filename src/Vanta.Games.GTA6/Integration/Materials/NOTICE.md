# NOTICE

Partes deste codigo sao portadas do SixNG (GPL-3.0), commit `9a248114`.
O modulo Vanta.Games.GTA6 e tratado como GPL (decisao do projeto), entao a porta e permitida.

- `ShaderRecordReader.cs`: layout do registro de shader ("atem", hash em +0, tabela de parametros em +0x20) de
  `crates/sixng-core/src/drawable.rs::shaders_at`.
- `EffectBindingsDb.cs`: modelo dos dados de `crates/sixng-core/src/shaderfx.rs` (textura do effect: slot, parametro,
  variavel de shader) e do subcomando `shader-bindings` de `crates/sixng-cli/src/main.rs`.
  O leitor binario de shaders.rpf (`shaderfx::read`) NAO foi portado: o Vanta le o JSON gerado pelo SixNG.

## Gerar `shader_effects.json` (entra na pasta dos dumps, nao no assembly)
```
sixng --game <jogo> --quiet shader-bindings "." > shader_effects_all.json     (~200 MB, ~90 s)
python Integration\Materials\Tools\make_effect_bindings.py shader_effects_all.json shader_effects.json   (~690 KB)
```
O JSON contem dados derivados da instalacao do usuario; nao distribuir.
