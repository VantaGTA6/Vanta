# NOTICE (Ai)

Portado do SixNG (GPL-3.0), commit `9a248114`. O modulo Vanta.Games.GTA6 e tratado como GPL (decisao do projeto), entao a porta e permitida.

| Arquivo C# | Origem (Rust) | O que |
|---|---|---|
| `NavMesh.cs` | `crates/sixng-core/src/navmesh.rs` | `is_navmesh`, leitura das listas paginadas, `decode`, `flag_counts`. Nao portado: `NavMesh::glb` (exportacao GLB). |
| `PathGraph.cs` | `crates/sixng-core/src/paths.rs` | `nodes`, `link_records`, `links`, `junctions`, tabelas `NODE_FLAGS`/`LINK_FLAGS`, `f16`. Reaproveita `Integration\Ped\Meta7a.cs` (port de `meta7a.rs`). |
| `AiIntegration.cs` | proprio | Caminhos dos archives e carregamento por offset. |

- Nomes de flags: hashes recuperados pelo SixNG (`PNF_*`, `PNLF_*`); os entre colchetes sao inferidos pela geometria, nao do jogo.
- Os dumps e as referencias de teste saem da instalacao do usuario; `Tests\Ai\Data` so tem contagens, caixas e flags.
- Linha para o `NOTICE.md` da raiz (integrador): `Integration\Ai`: navmesh.rs e paths.rs do SixNG (GPL-3.0, `9a248114`).
