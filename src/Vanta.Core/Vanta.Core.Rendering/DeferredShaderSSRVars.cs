using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class DeferredShaderSSRVars : ShaderVarBuffer
{
	public ShaderVar View = new ShaderVar(ShaderVarType.Float4x4, "View");

	public ShaderVar ViewProj = new ShaderVar(ShaderVarType.Float4x4, "ViewProj");

	public ShaderVar ViewProjInv = new ShaderVar(ShaderVarType.Float4x4, "ViewProjInv");

	public ShaderVar ProjInv = new ShaderVar(ShaderVarType.Float4x4, "ProjInv");

	public ShaderVar Proj = new ShaderVar(ShaderVarType.Float4x4, "Proj");

	public ShaderVar SampleCount = new ShaderVar(ShaderVarType.UInt, "SampleCount");

	public ShaderVar SceneHiZMips = new ShaderVar(ShaderVarType.UInt, "SceneHiZMips");

	public ShaderVar Unused1 = new ShaderVar(ShaderVarType.UInt, "Unused1");

	public ShaderVar Unused2 = new ShaderVar(ShaderVarType.UInt, "Unused2");

	public ShaderVar SceneWidth = new ShaderVar(ShaderVarType.UInt, "SceneWidth");

	public ShaderVar SceneHeight = new ShaderVar(ShaderVarType.UInt, "SceneHeight");

	public ShaderVar SceneWidthInv = new ShaderVar(ShaderVarType.Float, "SceneWidthInv");

	public ShaderVar SceneHeightInv = new ShaderVar(ShaderVarType.Float, "SceneHeightInv");

	public DeferredShaderSSRVars()
	{
		Name = "DeferredSSRVars";
		Init(true, View, ViewProj, ViewProjInv, ProjInv, Proj, SampleCount, SceneHiZMips, Unused1, Unused2, SceneWidth, SceneHeight, SceneWidthInv, SceneHeightInv);
	}
}
