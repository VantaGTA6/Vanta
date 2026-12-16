using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class DeferredShaderHiZVars : ShaderVarBuffer
{
	public ShaderVar ProjInv = new ShaderVar(ShaderVarType.Float4x4, "ProjInv");

	public ShaderVar SampleCount = new ShaderVar(ShaderVarType.UInt, "SampleCount");

	public ShaderVar Unused1 = new ShaderVar(ShaderVarType.UInt, "Unused1");

	public ShaderVar SceneWidthInv = new ShaderVar(ShaderVarType.Float, "SceneWidthInv");

	public ShaderVar SceneHeightInv = new ShaderVar(ShaderVarType.Float, "SceneHeightInv");

	public DeferredShaderHiZVars()
	{
		Name = "DeferredHiZVars";
		Init(true, ProjInv, SampleCount, Unused1, SceneWidthInv, SceneHeightInv);
	}
}
