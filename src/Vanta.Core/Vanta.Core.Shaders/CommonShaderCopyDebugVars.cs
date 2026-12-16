namespace Vanta.Core.Shaders;

public class CommonShaderCopyDebugVars : ShaderVarBuffer
{
	public ShaderVar SampleCount = new ShaderVar(ShaderVarType.UInt, "DebugSampleCount");

	public ShaderVar SampleMult = new ShaderVar(ShaderVarType.Float, "DebugSampleMult");

	public ShaderVar DepthDisplay = new ShaderVar(ShaderVarType.UInt, "DebugDepthDisplay");

	public ShaderVar AlphaDisplay = new ShaderVar(ShaderVarType.UInt, "DebugAlphaDisplay");

	public CommonShaderCopyDebugVars()
	{
		Name = "CommonDebugCopyVars";
		Init(true, SampleCount, SampleMult, DepthDisplay, AlphaDisplay);
	}
}
