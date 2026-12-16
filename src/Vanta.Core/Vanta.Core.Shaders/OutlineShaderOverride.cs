using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Core.Shaders;

public class OutlineShaderOverride : ShaderOverride
{
	public Vector4 OutlineColour;

	public Vector4 FillColour;

	public Light Light;

	public Bone Bone;
}
