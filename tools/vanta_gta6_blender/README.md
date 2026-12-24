# Importar GTA6 do Vanta (add-on do Blender)

Importa os arquivos gerados por "Exportar para Blender" no Vanta (GTA6):
- objeto: `<nome>.glb` e a pasta `<nome>_tex\`
- ped: `<modelo>.glb` e `<modelo>.hair.glb`

E faz o vai-e-volta de cenas com o editor de mapa do Vanta (`*.vanta-blender.json`).

## Instalar
0. No World Editor do Vanta: Mapa > Blender > "Salvar complemento do Blender…" grava o `.zip` pronto para o passo 1.
1. Blender > Edit > Preferences > Add-ons > Install from Disk, e escolha `__init__.py` desta pasta. Também dá para zipar a pasta e instalar o `.zip`.
2. Ative "Importar GTA6 do Vanta".
3. Use File > Import > GTA6 do Vanta (.glb) e escolha o `.glb` do modelo. O `.hair.glb` ao lado entra junto.

## Cena do editor de mapa (ida e volta)
1. No Vanta: Mapa > Blender > "Exportar edições do projeto…" (só o que o projeto mudou) ou "Exportar área ao redor da câmera…" (tudo que é editável num raio).
2. No Blender: File > Import > Cena do Vanta (.vanta-blender.json). Cada placement vira um objeto com o modelo do jogo, se você deixou marcado "Levar os modelos do jogo" na exportação (eles ficam na pasta `<cena>-modelos`, ao lado do arquivo, com o tamanho de textura escolhido). Sem os modelos, vira um cubo de referência. A cena fica perto da origem do Blender; o deslocamento é guardado e devolvido na exportação.
3. Mova, gire, escale, duplique (Shift+D) ou apague objetos. Para um objeto novo use a aba **Vanta** da barra lateral (N) > "Novo placement do Vanta" (pede o ID do modelo, ex. `levels.rpf@35a818010`).
4. File > Export > Cena do Vanta (.vanta-blender.json).
5. No Vanta: Mapa > Blender > "Importar alterações do Blender…". Aparece a lista de movidos, adicionados e excluídos, com avisos; nada muda até você clicar em "Aplicar ao projeto". Depois salve o projeto (o anterior fica como `.bak`).

Os metadados ficam nas propriedades personalizadas de cada objeto: `vanta_key` (qual placement é), `vanta_model`, `vanta_name`. Objetos sem `vanta_model` são ignorados. Uma cópia feita com Shift+D vira um objeto novo no Vanta.

## Sem interface
```
blender -b --factory-startup --python __init__.py -- <arquivo.glb> --render preview.png --save cena.blend
blender -b --factory-startup --python __init__.py -- <cena.vanta-blender.json> [--models pasta] --export-scene volta.vanta-blender.json
```

## Testes (sem Blender)
```
python -I tools/vanta_gta6_blender/tests/test_scene_roundtrip.py
```
