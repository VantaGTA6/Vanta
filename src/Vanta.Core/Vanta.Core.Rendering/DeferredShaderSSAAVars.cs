using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class DeferredShaderSSAAVars : ShaderVarBuffer
{
	public ShaderVar SampleCount = new ShaderVar(ShaderVarType.UInt, "SSAASampleCount");

	public ShaderVar SampleMult = new ShaderVar(ShaderVarType.Float, "SSAASampleMult");

	public ShaderVar TexelSizeX = new ShaderVar(ShaderVarType.Float, "SSAATexelSizeX");

	public ShaderVar TexelSizeY = new ShaderVar(ShaderVarType.Float, "SSAATexelSizeY");

	public DeferredShaderSSAAVars()
	{
		Name = "DeferredSSAAVars";
		Init(true, SampleCount, SampleMult, TexelSizeX, TexelSizeY);
	}
}
