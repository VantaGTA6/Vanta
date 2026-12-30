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

## What the Explorer shows

The side bar has one section for each kind of content. Everything is read from your copy of the game.

| Section | What you can do |
|---|---|
| Files | browse the archives, search (`type:model size:>1mb`), preview, export models to GLB and textures to PNG or DDS |
| Characters, Vehicles, Weapons | see them assembled, change clothes, hair, parts and paint, export |
| Interiors, Collision | rooms, portals and furniture sets; collision and navigation of the map |
| Animations, Cutscenes | play clips on a model; play whole cutscenes with cast, faces, cameras, scenery, sound and subtitles |
| Particles | play and inspect the effects |
| Audio | find what is said in the missions by its text, character or mission, listen and save it; every sound by audio bank |
| Videos | list them and save them as Bink 2 (Vanta does not play them) |
| Textures, Text, Scripts, Metadata | open, inspect and export |

Both apps are in English and Portuguese, light or dark (the theme button, top right).

## What is in this repository

| Path | What it is |
|---|---|
| `src/Vanta` | `Vanta.exe`, the World Editor: 3D viewer and map editor |
| `src/Vanta.Explorer` | `Vanta.Explorer.exe`, the archive explorer with export to Blender |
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
- Optional: Blender 5.x for the add-on

## Install a release

The two apps are released apart, each with its own version (up to 0.5.0 they shared one page):

| App | Downloads | File |
|---|---|---|
| Vanta Explorer | [Newest Explorer](https://github.com/VantaGTA6/Vanta/releases/latest) | `Vanta-Explorer-<version>-win-x64.zip` |
| Vanta World Editor | [World Editor 0.7.0](https://github.com/VantaGTA6/Vanta/releases/tag/world-editor-v0.7.0) | `Vanta-WorldEditor-<version>-win-x64.zip` |

Every version is in [Releases](https://github.com/VantaGTA6/Vanta/releases). Check the zip against the `SHA256SUMS.txt` of the same page
(`Get-FileHash <zip> -Algorithm SHA256`), unzip it anywhere and start the `.exe`. The apps need the
[.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64).

## First run

On the first start a setup window asks for the **game folder**: the folder of your copy of GTA VI that holds the
`.rpf` archives, such as `common.rpf`. Then click **Build index** once. Vanta reads the archives itself and keeps the
result (archive indices, asset names, ped, map, cutscene and shader tables) in `%LOCALAPPDATA%\Vanta\GTA6\index`.
The first build takes a while and needs about 10 GB of free disk space; it can be stopped and continues where it stopped. Without it the archives still open,
but names, peds, vehicles, cutscenes, text tables and the map are limited, and the windows say what is missing.

Under advanced options you can also point to a folder of dumps exported by another tool. It is never required: Vanta
uses it only for what its own index cannot build (see [Game data](#game-data)).

The choices are saved in `Vanta.Settings.ini` next to the `.exe`. Start the app with `--setup` to open the window
again. The environment variables `GTA6_GAME_DIR` and `SIXNG_DUMPS` (imported dumps folder) still work and take
precedence when they point to something that exists. `VANTA_GTA6_INDEX` moves the index folder.

## Build and run

```powershell
git clone https://github.com/VantaGTA6/Vanta.git
cd Vanta
dotnet build src\Vanta\Vanta.csproj
dotnet build src\Vanta.Explorer\Vanta.Explorer.csproj
& ".\src\Vanta.Explorer\bin\Debug\net10.0-windows7.0\Vanta.Explorer.exe"
```

The `export\` folder at the repository root is git-ignored: keep dumps and exports there.

To build the release zip of an app (Release build, PDBs without local paths, checked for game data and local paths,
plus `SHA256SUMS.txt`) into a folder of `export\release` named after its tag:

```powershell
powershell -File tools\package.ps1 -App Explorer -Version 0.1.0      # tag explorer-v0.1.0
powershell -File tools\package.ps1 -App WorldEditor -Version 0.1.0   # tag world-editor-v0.1.0
```

Every push and pull request runs [`.github/workflows/ci.yml`](.github/workflows/ci.yml): a guard
(`tools\guard_repo.ps1`) that fails on game files, dumps, machine paths, keys or executables, then the build of both
apps and the tests that need no game files. Run the guard locally with `powershell -File tools\guard_repo.ps1`.
Format notes are in [`docs/formats`](docs/formats/README.md).

## Map editor

Open `Vanta.exe` with the world loaded in edit mode and use the **Mapa** [Map] menu. The names below are the
Portuguese ones, with the English ones in brackets.

1. **Mapa → Novo projeto** [New project] (**Ctrl+N**), or **Abrir projeto…** [Open project] (**Ctrl+O**) for a `.vanta-map.json`
   file. **Projetos recentes** [Recent projects] opens one of the last eight where you left the camera, and
   `Vanta.exe my-map.vanta-map.json` opens a project from the start.
2. **Mapa → Ir para…** [Go to] or **Ctrl+G** takes the camera to an interior, a mission scene, a place you saved or pasted
   coordinates. The search also reads the names of the rooms: "bank" stops inside the bank.
3. Right-click an object to select it and use the viewport gizmos to move, rotate and scale it. The panel on the right
   (**N** shows and hides it) has its position, rotation and scale to type or drag. To select several:
   - **Shift** and drag with the right button to draw a rectangle: the objects that are whole inside it and in sight are
     selected. **Ctrl** adds to what is already selected, here and in a single click.
   - **Mapa → Selecionar** [Select] adds the objects of the same model around the selected one, or everything up to 5 or 15 m
     from it.
4. **Mapa → Adicionar objeto…** [Add object] searches archetypes by name or model id. The object follows the mouse until you
   click; **Q** and **E** turn it, and every click places another one. Copy, paste, duplicate, delete, undo and redo are in the
   same menu, and with an object selected:
   - **Colocar mais iguais** [Place more like it] (**Ctrl+M**) puts the same object, turned and scaled the same way, at the mouse.
   - **Repetir em linha…** [Repeat in a row] (**Ctrl+R**) makes a fence, a wall or a line of posts, one right after the other
     or at the distance you choose.
   - **Voltar ao original** [Back to the original] undoes the changes to that object only.
   - **Onde está…** [Where is] opens with the other places where the game uses the same model.
5. **Mapa → Alterações do projeto…** [Project changes] lists what was added, moved or deleted, takes you to each one and
   puts back only the ones you choose.
6. **Mapa → Salvar projeto** [Save project] or **Ctrl+S**. The title of the window has the name of the project, and an asterisk
   while there are unsaved changes.

Work that is not saved is copied to `%LOCALAPPDATA%\Vanta\Recovery` every 20 seconds at most. If the app closes before you
save, the next start offers to bring the work back. The copy goes away when you save or decide not to.

A project stores your changes on top of the base map version it was created with, so open it with that version.
Direct editing covers individual HD entities; batched instances, MLO interior parts and aggregated LOD models
can be inspected.

Start `Vanta.exe --diagnostics` to capture the viewport and inspect the camera and LOD streaming from a terminal, and use
**Mapa → Exportar cena para SixM…** [Export scene for SixM] to prepare object additions and a spawn point for a server.

## Blender add-on

In the World Editor, **Mapa → Blender → Salvar complemento do Blender…** saves the add-on as a `.zip` (its source is
`tools/vanta_gta6_blender`). Install it from **Edit → Preferences → Add-ons → Install from Disk**, enable
"Importar GTA6 do Vanta", then use **File → Import → GTA6 do Vanta (.glb)**. A `.hair.glb` next to a ped export is
imported with it.

The same menu exports the area around the camera, or the edits of the project, with the game models. Open it in Blender with
**File → Import → Cena do Vanta**, move, copy or delete objects, export it back and import the changes in the World Editor.

## Tests

```powershell
powershell -File tools\verify.ps1
```

Tests that need the game, imported dumps or reference fixtures are skipped when those are missing. Set the paths with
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

## Game data

Vanta reads files from a copy of the game that you own. Data generated from those files (the index in
`%LOCALAPPDATA%\Vanta`, TOC dumps, `names.json`, `shader_effects*.json`, map and ped tables, test reference fixtures,
the hash-name strings file and the learned-name cache `names.local.json`) is not part of this repository and must not
be distributed.

Vanta does not decrypt the game's encrypted archive tables. A few things exist only there and come only from an
imported dumps folder when one is set: the exact archive file names (`toc_*.json`), the exact strand-hair links of
peds, and the story mission and arc names.

## Licence

- **Vanta**: zking0d

Vanta is licensed under the [GNU General Public License v3.0](LICENSE). It is a fan project, not affiliated with or
endorsed by Rockstar Games or Take-Two Interactive.

---

## Português (resumo)

Discord da comunidade: https://discord.gg/kn4qXazS9N

Vanta é um toolkit de modding de código aberto para GTA VI: lê os arquivos do jogo (versão Xbox v1.0.2.1), mostra
modelos, texturas, materiais, animações e física, edita o mapa e exporta para o Blender.

- O repositório não contém arquivos do jogo. Use a sua própria cópia e nunca publique arquivos do jogo, dumps ou
  dados extraídos deles em issues, PRs ou releases.
- O Explorer mostra personagens, veículos, armas, interiores, colisão, animações, cenas completas (com som e
  legendas), partículas, falas das missões com o texto, vídeos, texturas, textos, scripts e metadados. Em português ou
  inglês, no tema claro ou escuro.
- Compile com `dotnet build src\Vanta\Vanta.csproj` (requer Windows x64 e .NET 10 SDK). Na primeira execução uma
  janela pede a pasta do jogo; clique em **Build index** uma vez (o índice fica em `%LOCALAPPDATA%\Vanta`). Uma
  pasta de dumps importados é opcional. Abra a janela de novo com `--setup`.
- Rode os testes com `tools\verify.ps1`. Os testes que dependem do jogo ou de fixtures locais são pulados quando
  esses arquivos não existem.
- Licença GPL-3.0.
