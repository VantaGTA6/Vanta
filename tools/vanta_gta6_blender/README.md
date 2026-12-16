# Importar GTA6 do Vanta (add-on do Blender)

Importa os arquivos gerados por "Exportar para Blender" no Vanta (GTA6):
- objeto: `<nome>.glb` e a pasta `<nome>_tex\`
- ped: `<modelo>.glb` e `<modelo>.hair.glb`

## Instalar
1. Blender > Edit > Preferences > Add-ons > Install from Disk, e escolha `__init__.py` desta pasta. Também dá para zipar a pasta e instalar o `.zip`.
2. Ative "Importar GTA6 do Vanta".
3. Use File > Import > GTA6 do Vanta (.glb) e escolha o `.glb` do modelo. O `.hair.glb` ao lado entra junto.

## Sem interface
```
blender -b --factory-startup --python __init__.py -- <arquivo.glb> --render preview.png --save cena.blend
```

