# NOTICE

Partes deste codigo sao portadas do SixNG (GPL-3.0), commit `9a248114`.
O modulo Vanta.Games.GTA6 e tratado como GPL (decisao do projeto), entao a porta e permitida.

- `TocModels.cs`, `JsonTocProvider.cs`: formato de `sixng toc <archive> --files` (`sixng-cli/src/main.rs`, `Cmd::Toc`) e semantica dos campos de `sixng-core/src/rpf9toc.rs` (`FileEntry`: offset = 40 bits x16, stored = x16, flags, key id, tipo de recurso). O codigo apenas le o JSON; a cifra do SixNG nao foi portada.
