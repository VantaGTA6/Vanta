namespace Vanta.Core.Shaders;

public class DefaultShaderMeshVars : ShaderVarBuffer
{
	public ShaderVar TextureStatus = new ShaderVar(ShaderVarType.UInt, "TextureStatus");

	public ShaderVar TextureMode = new ShaderVar(ShaderVarType.UInt, "TextureMode");

	public ShaderVar MeshUVMode = new ShaderVar(ShaderVarType.UInt, "MeshUVMode");

	public ShaderVar MeshSkinMode = new ShaderVar(ShaderVarType.UInt, "MeshSkinMode");

	public ShaderVar RescaleNormals = new ShaderVar(ShaderVarType.UInt, "RescaleNormals");

	public ShaderVar ParamsMapConfig = new ShaderVar(ShaderVarType.UInt, "ParamsMapConfig");

	public ShaderVar NormalMapConfig = new ShaderVar(ShaderVarType.UInt, "NormalMapConfig");

	public ShaderVar NormalDoubleSided = new ShaderVar(ShaderVarType.UInt, "NormalDoubleSided");

	public ShaderVar DecalMode = new ShaderVar(ShaderVarType.UInt, "DecalMode");

	public ShaderVar ColourTintMode = new ShaderVar(ShaderVarType.UInt, "ColourTintMode");

	public ShaderVar EmissiveMult = new ShaderVar(ShaderVarType.Float, "EmissiveMult");

	public ShaderVar BumpScale = new ShaderVar(ShaderVarType.Float, "BumpScale");

	public ShaderVar AlphaScale = new ShaderVar(ShaderVarType.Float, "AlphaScale");

	public ShaderVar MeshSmoothness = new ShaderVar(ShaderVarType.Float, "MeshSmoothness");

	public ShaderVar MeshMetallicity = new ShaderVar(ShaderVarType.Float, "MeshMetallicity");

	public ShaderVar MeshParamsMult = new ShaderVar(ShaderVarType.Float, "MeshParamsMult");

	public ShaderVar NoiseSettings = new ShaderVar(ShaderVarType.Float4, "NoiseSettings");

	public ShaderVar TintSettings = new ShaderVar(ShaderVarType.Float4, "TintSettings");

	public ShaderVar DecalMasks = new ShaderVar(ShaderVarType.Float4, "DecalMasks");

	public ShaderVar ParamsMasks = new ShaderVar(ShaderVarType.Float4, "ParamsMasks");

	public ShaderVar MeshUVScaleOffset = new ShaderVar(ShaderVarType.Float4, "MeshUVScaleOffset");

	public ShaderVar MeshTransform = new ShaderVar(ShaderVarType.Float3x4, "MeshTransform");

	public ShaderVar MeshTransformMode = new ShaderVar(ShaderVarType.UInt, "MeshTransformMode");

	public ShaderVar MeshWindMode = new ShaderVar(ShaderVarType.UInt, "MeshWindMode");

	public ShaderVar MeshWindHeight = new ShaderVar(ShaderVarType.Float, "MeshWindHeight");

	public ShaderVar MeshWindAmount = new ShaderVar(ShaderVarType.Float, "MeshWindAmount");

	public ShaderVar MeshFoliageMode = new ShaderVar(ShaderVarType.UInt, "MeshFoliageMode");

	public ShaderVar MeshLayerControlSource = new ShaderVar(ShaderVarType.UInt, "MeshLayerControlSource");

	public ShaderVar MeshPadding1 = new ShaderVar(ShaderVarType.UInt, "MeshPadding1");

	public ShaderVar DepthBias = new ShaderVar(ShaderVarType.Float, "DepthBias");

	public DefaultShaderMeshVars()
	{
		Name = "DefaultShaderMeshVars";
		Init(true, TextureStatus, TextureMode, MeshUVMode, MeshSkinMode, RescaleNormals, ParamsMapConfig, NormalMapConfig, NormalDoubleSided, DecalMode, ColourTintMode, EmissiveMult, BumpScale, AlphaScale, MeshSmoothness, MeshMetallicity, MeshParamsMult, NoiseSettings, TintSettings, DecalMasks, ParamsMasks, MeshUVScaleOffset, MeshTransform, MeshTransformMode, MeshWindMode, MeshWindHeight, MeshWindAmount, MeshFoliageMode, MeshLayerControlSource, MeshPadding1, DepthBias);
	}
}
