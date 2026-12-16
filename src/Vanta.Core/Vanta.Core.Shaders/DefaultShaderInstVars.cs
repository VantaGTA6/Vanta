namespace Vanta.Core.Shaders;

public class DefaultShaderInstVars : ShaderVarBuffer
{
	public ShaderVar WorldViewProj = new ShaderVar(ShaderVarType.Float4x4, "WorldViewProj");

	public ShaderVar WorldView = new ShaderVar(ShaderVarType.Float4x4, "WorldView");

	public ShaderVar World = new ShaderVar(ShaderVarType.Float4x4, "World");

	public ShaderVar RelInv = new ShaderVar(ShaderVarType.Float4x4, "RelInv");

	public ShaderVar UVWTransform = new ShaderVar(ShaderVarType.Float3x4, "UVWTransform");

	public ShaderVar UseSkeleton = new ShaderVar(ShaderVarType.UInt, "UseSkeleton");

	public ShaderVar UseBone = new ShaderVar(ShaderVarType.UInt, "UseBone");

	public ShaderVar UseInstanceBuffer = new ShaderVar(ShaderVarType.UInt, "UseInstanceBuffer");

	public ShaderVar InstColourTint = new ShaderVar(ShaderVarType.Float, "InstColourTint");

	public ShaderVar InstanceBatchMin = new ShaderVar(ShaderVarType.Float4, "InstanceBatchMin");

	public ShaderVar InstanceBatchSize = new ShaderVar(ShaderVarType.Float4, "InstanceBatchSize");

	public ShaderVar InstanceScaleParams = new ShaderVar(ShaderVarType.Float4, "InstanceScaleParams");

	public DefaultShaderInstVars()
	{
		Name = "DefaultShaderInstVars";
		Init(true, WorldViewProj, WorldView, World, RelInv, UVWTransform, UseSkeleton, UseBone, UseInstanceBuffer, InstColourTint, InstanceBatchMin, InstanceBatchSize, InstanceScaleParams);
	}
}
