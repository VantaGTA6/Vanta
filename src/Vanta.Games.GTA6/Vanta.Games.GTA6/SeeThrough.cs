#nullable enable
using System;
using System.Linq;
using Vanta.Core.Engine;
using System.Numerics;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Games.GTA6;

/// <summary>
/// Glass of a previewed model. The deferred alpha pass blends into the geometry buffers, which the sky overwrites wherever
/// nothing solid is behind: windows vanished against it. The translucency pass draws after the sky, back to front.
/// </summary>
public static class SeeThrough
{
    /// <summary>A display choice, not a value read from the game: the lens material does not state its opacity.</summary>
    public const float ClearLensOpacity = 0.2f;

    static readonly JenkHash DecalMasks = JenkHash.GenHash("DecalMasks"), AlphaScale = JenkHash.GenHash("AlphaScale");

    /// <summary>Moves the blended meshes of <paramref name="piece"/> to the translucency pass. Returns how many.</summary>
    public static int DrawAfterSky(Piece piece)
    {
        int n = 0;
        foreach (var mesh in (piece.Lods ?? Array.Empty<PieceLod>()).SelectMany(l => l?.Models ?? Array.Empty<Model>()).SelectMany(m => m?.Meshes ?? Array.Empty<Mesh>()))
        {
            if (mesh is not { ShaderBucket: ShaderBucket.Alpha1, Shader: DefaultShader } || mesh.ShaderInputs is null
                || mesh.ShaderState.BlendState != ShaderState.Blend.Default || mesh.ShaderState.DepthState != ShaderState.Depth.DisableWrite) continue;
            Show(mesh.ShaderInputs);
            if (IsClearLens(mesh.Name)) mesh.ShaderInputs.SetFloat(AlphaScale, ClearLensOpacity);
            mesh.ShaderBucket = ShaderBucket.Translucency;
            n++;
        }
        return n;
    }

    /// <summary>Spectacles are "specs…" garments; sunglasses are "shades…" and keep their dark lens.</summary>
    public static bool IsClearLens(string? mesh) => mesh?.StartsWith("specs", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>The forward pass multiplies the opacity by the fourth decal mask, which the deferred one does not read.</summary>
    public static void Show(DataBag2 inputs) => inputs.SetFloat4(DecalMasks, new Vector4(1f, 1f, 0f, 1f));
}
