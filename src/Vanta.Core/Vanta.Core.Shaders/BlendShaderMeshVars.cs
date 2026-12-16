namespace Vanta.Core.Shaders;

public class BlendShaderMeshVars : ShaderVarBuffer
{
	public ShaderVar BumpScales = new ShaderVar(ShaderVarType.Float4, "BumpScales");

	public ShaderVar UVScaleOffset = new ShaderVar(ShaderVarType.Float4, "UVScaleOffset");

	public ShaderVar UVIndices = new ShaderVar(ShaderVarType.Float4, "UVIndices");

	public ShaderVar UVLookupIndex = new ShaderVar(ShaderVarType.Float4, "UVLookupIndex");

	public ShaderVar LODColourLevels = new ShaderVar(ShaderVarType.Float4, "LODColourLevels");

	public ShaderVar LODColourBlends = new ShaderVar(ShaderVarType.Float4, "LODColourBlends");

	public ShaderVar HBBScales = new ShaderVar(ShaderVarType.Float4, "HBBScales");

	public ShaderVar HBBOffsets = new ShaderVar(ShaderVarType.Float4, "HBBOffsets");

	public ShaderVar MeshTransform = new ShaderVar(ShaderVarType.Float3x4, "MeshTransform");

	public ShaderVar MeshTransformMode = new ShaderVar(ShaderVarType.UInt, "MeshTransformMode");

	public ShaderVar MeshUnused1 = new ShaderVar(ShaderVarType.UInt, "MeshUnused1");

	public ShaderVar MeshUnused2 = new ShaderVar(ShaderVarType.UInt, "MeshUnused2");

	public ShaderVar MeshUnused3 = new ShaderVar(ShaderVarType.UInt, "MeshUnused3");

	public ShaderVar RescaleNormals = new ShaderVar(ShaderVarType.UInt, "RescaleNormals");

	public ShaderVar BlendMode = new ShaderVar(ShaderVarType.UInt, "BlendMode");

	public ShaderVar DecalMode = new ShaderVar(ShaderVarType.UInt, "DecalMode");

	public ShaderVar MasksMode = new ShaderVar(ShaderVarType.UInt, "MasksMode");

	public BlendShaderMeshVars()
	{
		Name = "BlendShaderMeshVars";
		Init(true, BumpScales, UVScaleOffset, UVIndices, UVLookupIndex, LODColourLevels, LODColourBlends, HBBScales, HBBOffsets, MeshTransform, MeshTransformMode, MeshUnused1, MeshUnused2, MeshUnused3, RescaleNormals, BlendMode, DecalMode, MasksMode);
	}
}
