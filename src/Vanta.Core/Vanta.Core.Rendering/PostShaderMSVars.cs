using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class PostShaderMSVars : ShaderVarBuffer
{
	public ShaderVar SampleCount = new ShaderVar(ShaderVarType.UInt, "SampleCount");

	public ShaderVar SampleMult = new ShaderVar(ShaderVarType.Float, "SampleMult");

	public ShaderVar Padding1 = new ShaderVar(ShaderVarType.Float, "Padding1");

	public ShaderVar Padding2 = new ShaderVar(ShaderVarType.Float, "Padding2");

	public PostShaderMSVars()
	{
		Name = "PostShaderMSVars";
		Init(true, SampleCount, SampleMult, Padding1, Padding2);
	}
}
