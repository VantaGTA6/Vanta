using System;
using System.Collections.Generic;
using Vanta.Core.Shaders;

namespace Vanta.Core.Engine;

// CPU-side mesh inputs for the preview. No claim about GPU residency or shader execution.
public static class PreviewTextureInspection
{
    private static readonly string[] DefaultSlots =
        { "AlbedoMap", "NormalMap", "ParamsMap", "NoiseMap", "TintMap", "AlbedoMap2", "NormalMap2", "ParamsMap2" };

    public static MaterialInspectionRow[] Describe(PiecePack pack)
    {
        var rows = new List<MaterialInspectionRow>();
        if (pack?.Pieces == null) return rows.ToArray();
        int meshIndex = 0;
        foreach (var piece in pack.Pieces.Values)
        {
            if (piece?.AllModels == null) continue;
            foreach (var model in piece.AllModels)
            {
                if (model?.Meshes == null) continue;
                foreach (var mesh in model.Meshes)
                {
                    if (mesh == null) continue;
                    var shader = mesh.Shader?.GetType().Name ?? "Unknown";
                    var textures = mesh.Textures;
                    int count = Math.Max(mesh.Shader is DefaultShader ? 5 : 1, textures?.Length ?? 0);
                    for (int slot = 0; slot < count; slot++)
                    {
                        var texture = textures != null && slot < textures.Length ? textures[slot] : null;
                        string role = mesh.Shader is DefaultShader && slot < DefaultSlots.Length
                            ? DefaultSlots[slot] : $"Slot {slot}";
                        rows.Add(new(meshIndex, shader, $"[{slot}] {role}", mesh.Name ?? "",
                            texture?.Name ?? "", piece.Name ?? "", texture == null ? "" : $"{texture.Width} x {texture.Height}",
                            texture?.Format.ToString() ?? "", texture == null ? "Empty CPU slot" : "Prepared CPU input",
                            texture == null ? null : () => texture));
                    }
                    meshIndex++;
                }
            }
        }
        return rows.ToArray();
    }
}
