namespace Vanta.Core.Shaders;

public class OverlayShaderMeshVars : ShaderVarBuffer
{
	public ShaderVar ShadingMode = new ShaderVar(ShaderVarType.UInt, "ShadingMode");

	public ShaderVar ShadingMult = new ShaderVar(ShaderVarType.Float, "ShadingMult");

	public ShaderVar ShadingAdd = new ShaderVar(ShaderVarType.Float, "ShadingAdd");

	public ShaderVar AlphaMult = new ShaderVar(ShaderVarType.Float, "AlphaMult");

	public ShaderVar PBRParams = new ShaderVar(ShaderVarType.Float3, "PBRParams");

	public ShaderVar TransformMode = new ShaderVar(ShaderVarType.UInt, "TransformMode");

	public ShaderVar DepthBias = new ShaderVar(ShaderVarType.Float, "DepthBias");

	public ShaderVar PointSize = new ShaderVar(ShaderVarType.Float, "PointSize");

	public ShaderVar MeshPad1 = new ShaderVar(ShaderVarType.Float, "MeshPad1");

	public ShaderVar DisableRGBMultAlpha = new ShaderVar(ShaderVarType.UInt, "DisableRGBMultAlpha");

	public OverlayShaderMeshVars()
	{
		Name = "OutlineMeshVars";
		Init(true, ShadingMode, ShadingMult, ShadingAdd, AlphaMult, PBRParams, TransformMode, DepthBias, PointSize, MeshPad1, DisableRGBMultAlpha);
	}
}
