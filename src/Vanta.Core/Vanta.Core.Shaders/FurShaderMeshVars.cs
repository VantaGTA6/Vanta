namespace Vanta.Core.Shaders;

public class FurShaderMeshVars : ShaderVarBuffer
{
	public ShaderVar MeshTransform = new ShaderVar(ShaderVarType.Float3x4, "MeshTransform");

	public ShaderVar MeshTransformMode = new ShaderVar(ShaderVarType.UInt, "MeshTransformMode");

	public ShaderVar RescaleNormals = new ShaderVar(ShaderVarType.UInt, "RescaleNormals");

	public ShaderVar FurMode = new ShaderVar(ShaderVarType.UInt, "FurMode");

	public ShaderVar FurTintMode = new ShaderVar(ShaderVarType.UInt, "FurTintMode");

	public ShaderVar FurMaskMode = new ShaderVar(ShaderVarType.UInt, "FurMaskMode");

	public ShaderVar FurLayerCount = new ShaderVar(ShaderVarType.UInt, "FurLayerCount");

	public ShaderVar FurLayerCountInv = new ShaderVar(ShaderVarType.Float, "FurLayerCountInv");

	public ShaderVar FurLength = new ShaderVar(ShaderVarType.Float, "FurLength");

	public ShaderVar FurBumpScale = new ShaderVar(ShaderVarType.Float, "FurBumpScale");

	public ShaderVar FurFadeDistMin = new ShaderVar(ShaderVarType.Float, "FurFadeDistMin");

	public ShaderVar FurFadeDistMax = new ShaderVar(ShaderVarType.Float, "FurFadeDistMax");

	public ShaderVar FurFadeShadow = new ShaderVar(ShaderVarType.Float, "FurFadeShadow");

	public ShaderVar FurUVScaling = new ShaderVar(ShaderVarType.Float4, "FurUVScaling");

	public ShaderVar FurThresholds1 = new ShaderVar(ShaderVarType.Float4, "FurThresholds1");

	public ShaderVar FurThresholds2 = new ShaderVar(ShaderVarType.Float4, "FurThresholds2");

	public ShaderVar FurThresholds3 = new ShaderVar(ShaderVarType.Float4, "FurThresholds3");

	public ShaderVar FurThresholds4 = new ShaderVar(ShaderVarType.Float4, "FurThresholds4");

	public ShaderVar FurShadows1 = new ShaderVar(ShaderVarType.Float4, "FurShadows1");

	public ShaderVar FurShadows2 = new ShaderVar(ShaderVarType.Float4, "FurShadows2");

	public ShaderVar FurShadows3 = new ShaderVar(ShaderVarType.Float4, "FurShadows3");

	public ShaderVar FurShadows4 = new ShaderVar(ShaderVarType.Float4, "FurShadows4");

	public FurShaderMeshVars()
	{
		Name = "BlendShaderMeshVars";
		Init(true, MeshTransform, MeshTransformMode, RescaleNormals, FurMode, FurTintMode, FurMaskMode, FurLayerCount, FurLayerCountInv, FurLength, FurBumpScale, FurFadeDistMin, FurFadeDistMax, FurFadeShadow, FurUVScaling, FurThresholds1, FurThresholds2, FurThresholds3, FurThresholds4, FurShadows1, FurShadows2, FurShadows3, FurShadows4);
	}
}
