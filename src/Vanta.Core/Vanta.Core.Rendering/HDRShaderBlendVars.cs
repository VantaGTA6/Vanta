using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class HDRShaderBlendVars : ShaderVarBuffer
{
	public ShaderVar Blend = new ShaderVar(ShaderVarType.Float4, "blend");

	public HDRShaderBlendVars()
	{
		Name = "HDRLumBlendVars";
		Init(true, Blend);
	}
}
