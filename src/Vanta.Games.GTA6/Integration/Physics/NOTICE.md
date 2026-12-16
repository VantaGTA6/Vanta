# NOTICE (Physics)

Partes deste codigo sao portadas do SixNG (GPL-3.0), commit `9a248114`. O modulo Vanta.Games.GTA6 e tratado como GPL (decisao do projeto), entao a porta e permitida.

- `FragPhysics.cs`: portado de `crates/sixng-core/src/fragphys.rs` (`Archetype`, `BoundInfo`, `Group`, `Child`, `JointLimit`, `FragPhysics`, `bound_info`, `archetype`, `joint_limits`, `try_decode`, `drawable_bound`) e de `texture::f16` (`FragPhysicsDecoder.F16`).
- `FragTables.cs`: portado das tabelas e funcoes de nome de `fragphys.rs` (`TUNING_NAMES`, `GROUP_FLAGS`, `ROOT_FLAGS`, `LAYERS`, `group_flag_names`, `root_flag_names`, `layer_names`, `bound_kind_name`).
- `Cloth.cs`: portado de `crates/sixng-core/src/cloth.rs` (`Set`, `Edge`, `Cloth`, `is_cloth`, `read_set`, `parse`, `rest_matches`, `bbox`, `Volumes`, `parse_volumes`). Nao portado: scan de nomes (`names`) e export GLB.
- `PhysicsIntegration.cs`: codigo novo do Vanta. A leitura de recursos reaproveita `Ped.PedResource` (porta de `resource.rs`) e o nome do grupo usa `Names.NameHash.Joaat` (porta de `meta7a::joaat`).

Nao portado de `fragphys.rs`: `fragment_json`, `archetype_json`, `tunable_objects` / `build_tunable_objects` (precisam do leitor PSO e do indice `lod-links`, fora do escopo). Dados do jogo nao sao distribuidos: os JSONL de Tests\Physics\Data sao numeros derivados (amostras), nao bytes do jogo.
