namespace Vanta.Core.Shaders;

public class BillboardShaderInstVars : ShaderVarBuffer
{
	public ShaderVar World = new ShaderVar(ShaderVarType.Float4x4, "World");

	public ShaderVar WorldView = new ShaderVar(ShaderVarType.Float4x4, "WorldView");

	public ShaderVar WorldViewProj = new ShaderVar(ShaderVarType.Float4x4, "WorldViewProj");

	public ShaderVar ViewProj = new ShaderVar(ShaderVarType.Float4x4, "ViewProj");

	public ShaderVar ViewInv = new ShaderVar(ShaderVarType.Float4x4, "ViewInv");

	public ShaderVar InstanceBatchMin = new ShaderVar(ShaderVarType.Float4, "InstanceBatchMin");

	public ShaderVar InstanceBatchSize = new ShaderVar(ShaderVarType.Float4, "InstanceBatchSize");

	public ShaderVar InstanceScaleParams = new ShaderVar(ShaderVarType.Float4, "InstanceScaleParams");

	public ShaderVar InstanceMode = new ShaderVar(ShaderVarType.UInt, "InstanceMode");

	public ShaderVar Unused1 = new ShaderVar(ShaderVarType.UInt, "Unused1");

	public ShaderVar Unused2 = new ShaderVar(ShaderVarType.UInt, "Unused2");

	public ShaderVar Unused3 = new ShaderVar(ShaderVarType.UInt, "Unused3");

	public BillboardShaderInstVars()
	{
		Name = "BillboardInstVars";
		Init(true, World, WorldView, WorldViewProj, ViewProj, ViewInv, InstanceBatchMin, InstanceBatchSize, InstanceScaleParams, InstanceMode, Unused1, Unused2, Unused3);
	}
}
