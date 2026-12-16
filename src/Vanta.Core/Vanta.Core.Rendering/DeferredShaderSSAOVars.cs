using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class DeferredShaderSSAOVars : ShaderVarBuffer
{
	public ShaderVar View = new ShaderVar(ShaderVarType.Float4x4, "View");

	public ShaderVar ViewProj = new ShaderVar(ShaderVarType.Float4x4, "ViewProj");

	public ShaderVar ViewProjInv = new ShaderVar(ShaderVarType.Float4x4, "ViewProjInv");

	public ShaderVar SampleRadius = new ShaderVar(ShaderVarType.Float, "SSAOSampleRadius");

	public ShaderVar SampleCount = new ShaderVar(ShaderVarType.Int, "SSAOSampleCount");

	public ShaderVar SampleMult = new ShaderVar(ShaderVarType.Float, "SSAOSampleMult");

	public ShaderVar Downscale = new ShaderVar(ShaderVarType.Int, "SSAODownscale");

	public ShaderVar TexelSize = new ShaderVar(ShaderVarType.Float3, "TexelSize");

	public ShaderVar Strength = new ShaderVar(ShaderVarType.Float, "Strength");

	public DeferredShaderSSAOVars()
	{
		Name = "DeferredSSAOVars";
		Init(true, View, ViewProj, ViewProjInv, SampleRadius, SampleCount, SampleMult, Downscale, TexelSize, Strength);
	}
}
