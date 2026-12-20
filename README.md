<p align="center"><img src="branding/vanta_icon_512.png" width="88" alt="Vanta"></p>

# Vanta · Modding Toolkit for GTA VI

[**Join Vanta on Discord**](https://discord.gg/kn4qXazS9N) · [Build on Windows](#build-and-run) · [Contribute](#contributing) · [Report an issue](https://github.com/VantaGTA6/Vanta/issues)

<p align="center">
  <a href="src/Vanta.Explorer"><img width="49%" alt="Explorer workflow from archives to GLB" src="branding/explorer.svg"></a>
  <a href="src/Vanta"><img width="49%" alt="World Editor placement workflow" src="branding/world-editor.svg"></a>
</p>

Vanta is an open-source modding toolkit for GTA VI. It reads the game's archives (Xbox build v1.0.2.1),
previews models, textures, materials, animations and physics, edits map placements, and exports to Blender.

> Vanta ships no game files. You need your own copy of the game. Never share game files, dumps or data
> generated from them in issues, pull requests or releases.

## Screenshots

Actual application captures from the Vanta community showcase.

### Vanta Explorer

![Vanta Explorer archive browser and 3D inspection](branding/screenshots/explorer-archive-browser.png)

![Vanta Explorer experimental material preview](branding/screenshots/explorer-material-preview.png)

### Vanta World Editor

![Vanta World Editor 3D scene and map editing interface](branding/screenshots/world-editor.png)

## Getting started

| Start here | Source | Workflow |
| --- | --- | --- |
| Inspect a model | [Explorer](src/Vanta.Explorer) | Browse archives and preview assets before exporting a GLB. |
| Edit a scene | [World Editor](src/Vanta) | [Place and transform objects](#map-editor) in a local map project. |
| Work in Blender | [Blender add-on](tools/vanta_gta6_blender) | [Import an export](#blender-add-on) into Blender. |

**More from Vanta** · [Natives](https://github.com/VantaGTA6/natives) · [Database](https://github.com/VantaGTA6/database) · [Zombies](https://github.com/VantaGTA6/zombies)

## What is in this repository

| Path | What it is |
|---|---|
| `src/Vanta` | `Vanta.exe`, the World Editor: 3D viewer and map editor |
| `src/Vanta.Explorer` | `Vanta.Explorer.exe`, the archive explorer with **Exportar para Blender** (export to Blender) |
| `src/Vanta.Core`, `src/Vanta.Forms*` | engine, renderer (Direct3D 11), physics (BepuPhysics2) and UI |
| `src/Vanta.Games.GTA6` | GTA VI formats: RPF9, resources, textures (BCPack), meshes, skeletons, map, materials |
| `src/Vanta.Games.GTA6.Integration.Tests` | xUnit tests |
| `tools/vanta_gta6_blender` | Blender add-on that imports Vanta's `.glb` exports |
| `tools/gta6` | Python reference decoders and CLI |
| `tools/verify.ps1` | builds and runs the tests |

## Requirements

- Windows 10 or 11, x64, with a Direct3D 11 GPU
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- Your own copy of GTA VI (Xbox v1.0.2.1 file layout)
- Optional: [SixNG](https://github.com/holdmysocks/SixNG) built locally, for the features that read its dumps
  (names, materials, map, animation and ped data)
- Optional: Blender 5.x for the add-on

## Install a release

Download `Vanta-Explorer-<version>-win-x64.zip` or `Vanta-WorldEditor-<version>-win-x64.zip` from
[Releases](https://github.com/VantaGTA6/Vanta/releases), check it against `SHA256SUMS.txt`
(`Get-FileHash <zip> -Algorithm SHA256`), unzip it anywhere and start the `.exe`. The apps need the
[.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64).

## First run

On the first start a setup window asks for:

1. **Game folder** (required): the folder of your copy of GTA VI that holds the `.rpf` archives, such as `common.rpf`.
2. **SixNG dumps folder** (optional): the JSON files SixNG writes from your game copy. They give real asset names,
   materials, map placements and ped data.
3. **sixng.exe** (optional): your own SixNG build, used for whole-character export to Blender and the archive tree.

Each entry is checked as you type and explained in the window. The choices are saved in `Vanta.Settings.ini` next to
the `.exe`. Start the app with `--setup` to open the window again. The environment variables `GTA6_GAME_DIR`,
`SIXNG_DUMPS` and `SIXNG_EXE` still work and take precedence when they point to something that exists.

## Build and run

```powershell
git clone https://github.com/VantaGTA6/Vanta.git
cd Vanta
dotnet build src\Vanta\Vanta.csproj
dotnet build src\Vanta.Explorer\Vanta.Explorer.csproj
& ".\src\Vanta.Explorer\bin\Debug\net10.0-windows7.0\Vanta.Explorer.exe"
```

The `export\` folder at the repository root is git-ignored: keep dumps and exports there. The setup window finds
`export\sixng_dumps` and `tools\SixNG\target\release\sixng.exe` on its own when they exist.

To build the release zips (Release build, PDBs without local paths, checked for game data and local paths, plus
`SHA256SUMS.txt`) into `export\release`:

```powershell
powershell -File tools\package.ps1 -Version 0.1.0
```

Every push and pull request runs [`.github/workflows/ci.yml`](.github/workflows/ci.yml): a guard
(`tools\guard_repo.ps1`) that fails on game files, dumps, machine paths, keys or executables, then the build of both
apps and the tests that need no game files. Run the guard locally with `powershell -File tools\guard_repo.ps1`.
Format notes are in [`docs/formats`](docs/formats/README.md).

## Map editor

The app menus are in Portuguese for now; English glosses are in brackets. Open `Vanta.exe` with the world loaded
in edit mode and use the **Mapa** [Map] menu.

1. **Mapa → Novo projeto** [New project], or **Abrir projeto…** [Open project] for a `.vanta-map.json` file.
2. With the **Entity** tool, select an object and use the viewport gizmos to move, rotate and scale it.
3. **Mapa → Adicionar objeto…** [Add object] searches archetypes by name or model id and places the object in front
   of the camera. Copy, paste, duplicate, delete, undo and redo are in the same menu.
4. **Mapa → Salvar projeto** [Save project] or **Ctrl+S**. An asterisk in the menu marks unsaved changes.

A project stores your changes on top of the base map version it was created with, so open it with that version.
Direct editing covers individual HD entities; batched instances, MLO interior parts and aggregated LOD models
can be inspected.

Start `Vanta.exe --diagnostics` to capture the viewport and inspect the camera and LOD streaming from a terminal, and use
**Mapa → Exportar cena para SixM…** [Export scene for SixM] to prepare object additions and a spawn point for a server.

## Blender add-on

Install `tools/vanta_gta6_blender/__init__.py` from **Edit → Preferences → Add-ons → Install from Disk**, enable
"Importar GTA6 do Vanta", then use **File → Import → GTA6 do Vanta (.glb)**. A `.hair.glb` next to a ped export is
imported with it.

## Tests

```powershell
powershell -File tools\verify.ps1
```

Tests that need the game, SixNG dumps or reference fixtures are skipped when those are missing. Set the paths with
environment variables (`GTA6_GAME_DIR`, `SIXNG_DUMPS`, `VANTA_TEST_FIXTURES` and others named in the skip
messages), or put the same keys in a git-ignored `src/Vanta.Games.GTA6.Integration.Tests/TestEnv.local.json`:

```json
{ "GTA6_GAME_DIR": "<game-folder>", "SIXNG_DUMPS": "<repo>\\export\\sixng_dumps" }
```

The reference fixtures are generated from game files, so they are not distributed. Generate them locally into each
test folder's `Data\` (git-ignored) or into `VANTA_TEST_FIXTURES\<Feature>\`.

## Contributing

Issues and pull requests are welcome. Keep game files, dumps, extracted data and private logs out of them.
By contributing you agree that your work is licensed under GPL-3.0.

## Credits and licence

- **Vanta**: zking0d
- **SixNG** (holdmysocks, GPL-3.0) and **VIctory** (Marvisak, GPL-3.0): GTA VI formats. See [`NOTICE.md`](NOTICE.md).

Vanta is licensed under the [GNU General Public License v3.0](LICENSE). It is a fan project, not affiliated with or
endorsed by Rockstar Games or Take-Two Interactive.

---

## Português (resumo)

Discord da comunidade: https://discord.gg/kn4qXazS9N

Vanta é um toolkit de modding de código aberto para GTA VI: lê os arquivos do jogo (versão Xbox v1.0.2.1), mostra
modelos, texturas, materiais, animações e física, edita o mapa e exporta para o Blender.

- O repositório não contém arquivos do jogo. Use a sua própria cópia e nunca publique arquivos do jogo, dumps ou
  dados extraídos deles em issues, PRs ou releases.
- Compile com `dotnet build src\Vanta\Vanta.csproj` (requer Windows x64 e .NET 10 SDK). Na primeira execução uma
  janela pede a pasta do jogo e, se quiser, a pasta de dumps do SixNG e o `sixng.exe`; abra-a de novo com `--setup`.
- Rode os testes com `tools\verify.ps1`. Os testes que dependem do jogo ou de fixtures locais são pulados quando
  esses arquivos não existem.
- Licença GPL-3.0. Créditos ao SixNG e ao VIctory em [`NOTICE.md`](NOTICE.md).
