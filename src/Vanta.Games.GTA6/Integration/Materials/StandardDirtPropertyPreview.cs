using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>
/// Primary-property preview only. Native descriptor index and dataflow support
/// G as roughness-like and R as a metallic-like diffuse attenuation input.
/// No claim of the complete original formula, B/A meaning or second-layer blend.
/// </summary>
public static class StandardDirtPropertyPreview
{
    public static bool IsCandidate(Texture texture, uint sourceDxgi)
    {
        if (texture is not { Depth: 1, IsCube: false, Width: > 0, Height: > 0, MipLevels: > 0, Data.Length: > 0 })
            return false;
        return (sourceDxgi,texture.Format) is (71,TextureFormat.BC1) or (74,TextureFormat.BC2)
            or (77,TextureFormat.BC3) or (98,TextureFormat.BC7)
            or (28,TextureFormat.A8B8G8R8) or (87,TextureFormat.A8R8G8B8)
            or (49,TextureFormat.R8G8U) or (83,TextureFormat.BC5);
    }
}
