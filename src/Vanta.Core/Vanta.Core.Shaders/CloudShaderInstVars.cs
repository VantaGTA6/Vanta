namespace Vanta.Core.Shaders;

public class CloudShaderInstVars : ShaderVarBuffer
{
	public ShaderVar World = new ShaderVar(ShaderVarType.Float4x4, "World");

	public ShaderVar WorldView = new ShaderVar(ShaderVarType.Float4x4, "WorldView");

	public ShaderVar WorldViewProj = new ShaderVar(ShaderVarType.Float4x4, "WorldViewProj");

	public ShaderVar RescaleNormals = new ShaderVar(ShaderVarType.UInt, "RescaleNormals");

	public ShaderVar DoubleSided = new ShaderVar(ShaderVarType.UInt, "DoubleSided");

	public ShaderVar UseDiffuseMap = new ShaderVar(ShaderVarType.UInt, "UseDiffuseMap");

	public ShaderVar UseNormalMap = new ShaderVar(ShaderVarType.UInt, "UseNormalMap");

	public ShaderVar UseSkeleton = new ShaderVar(ShaderVarType.UInt, "UseSkeleton");

	public ShaderVar UseBone = new ShaderVar(ShaderVarType.UInt, "UseBone");

	public ShaderVar Unused1 = new ShaderVar(ShaderVarType.UInt, "Unused1");

	public ShaderVar Unused2 = new ShaderVar(ShaderVarType.UInt, "Unused2");

	public CloudShaderInstVars()
	{
		Name = "CloudInstVars";
		Init(true, World, WorldView, WorldViewProj, RescaleNormals, DoubleSided, UseDiffuseMap, UseNormalMap, UseSkeleton, UseBone, Unused1, Unused2);
	}
}
