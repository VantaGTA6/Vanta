using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class DeferredShaderSSAOConsts : ShaderVarBuffer
{
	public ShaderVar Noise = new ShaderVar(ShaderVarType.Float4, "SSAONoise", 16);

	public ShaderVar Samples = new ShaderVar(ShaderVarType.Float4, "SSAOSamples", 64);

	public DeferredShaderSSAOConsts()
	{
		Name = "DeferredSSAOConsts";
		Init(true, Noise, Samples);
	}
}
