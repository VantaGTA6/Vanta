# NOTICE

Partes deste codigo sao portadas do SixNG (GPL-3.0), commit `9a248114`.
O modulo Vanta.Games.GTA6 e tratado como GPL (decisao do projeto), entao a porta e permitida.

- `ClipModels.cs`, `ClipDictionaryParser.cs`, `ClipSampling.cs`: portados de `crates/sixng-core/src/anim.rs`
  (`ClipDictionary::parse`, `animation`, `block`, `class10`, `walk_map`, `join`, `clip_tracks`, `window_keys`, `clip_mover`, `mover_at`, `all_tracks`).
- `ClipDictionaryLoader.cs`: equivale a `dictionary_bytes` / `Resource::load` de `resource.rs` (streams zlib colados), mas le a cadeia a partir do offset do TOC em vez do indice por carving.
- `ClipPlayer.cs`: codigo novo do Vanta (aplica as tracks ao `Gta6DecodedSkeleton`); nao existe no SixNG.

O cabecalho de `anim.rs` diz que contem codigo MIT portado (ver `THIRD_PARTY_NOTICES.md` do SixNG); essa atribuicao continua valendo para este port.

## Player (codigo novo do Vanta, sem porta)

- `ClipPlaybackClock.cs`, `NativeClipPlayback.cs`, `BoneOverlay.cs`, `NativeSkinPreview.cs` e as mudancas em
  `ClipPlayerAnimator.cs` sao codigo novo. As convencoes seguidas (id do osso = joaat do nome em minusculas, valores
  das tracks absolutos que substituem o repouso, quaternions xyzw, Z-up -> Y-up do glTF) foram conferidas na leitura
  do SixNG `anim.rs`/`gltf.rs` e da documentacao do Leonida Forge (`docs/animation.md`), ambos GPL-3.0; nenhum trecho
  de codigo foi copiado.

## Props animados e cutscenes

- `MapClipCatalog.cs`, `NativeSkinPreview.cs` (malhas rigidas, layout PNCCCTTTX), `GTA6Map.PropAnimation.cs`: codigo novo do Vanta.
  A regra "clipe com o nome do modelo" e a convencao de dicionario de clipes de arquetipo do GTA V, conferida nos dados.
- `Cutscenes.cs`: formato do catalogo e nomes de dicionario (`cin@cena`, secoes) do SixNG `cutscene.rs`; juncao de secoes
  via `ClipDictionary.Join` (porta de `anim.rs::join`); tipos de ator pelo nome da animacao e FOV de camera (0x4A5A04F4)
  adaptados do OpenSix `Gta6Cutscene.cs` (https://github.com/mybugga/OpenSix).
- Mascara de ossos do modelo (`Gta6DrawableDecoder.ReadModelBoneMask`): leitura adaptada do OpenSix `Gta6Drawable`.
