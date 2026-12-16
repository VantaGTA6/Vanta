using System.Numerics;
using Vanta.Core.Rendering.DirectX;

namespace Vanta.Core.Shaders;

public class OutlineShaderLayer
{
	public GpuTexture MaskTex;

	public Vector4 OutlineColour;

	public Vector4 FillColour;

	public bool UsedThisFrame;
}
