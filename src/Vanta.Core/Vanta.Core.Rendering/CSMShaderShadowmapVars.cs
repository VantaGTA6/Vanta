using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class CSMShaderShadowmapVars : ShaderVarBuffer
{
	public ShaderVar CamScenePos = new ShaderVar(ShaderVarType.Float4, "CamScenePos");

	public ShaderVar CamSceneView = new ShaderVar(ShaderVarType.Float4x4, "CamSceneView");

	public ShaderVar LightView = new ShaderVar(ShaderVarType.Float4x4, "LightView");

	public ShaderVar LightDir = new ShaderVar(ShaderVarType.Float4, "LightDir");

	public ShaderVar CascadeOffsets = new ShaderVar(ShaderVarType.Float4, "CascadeOffsets", 8);

	public ShaderVar CascadeScales = new ShaderVar(ShaderVarType.Float4, "CascadeScales", 8);

	public ShaderVar CascadeDepths = new ShaderVar(ShaderVarType.Float4, "CascadeDepths", 8);

	public ShaderVar CascadeCount = new ShaderVar(ShaderVarType.Int, "CascadeCount");

	public ShaderVar CascadeVisual = new ShaderVar(ShaderVarType.Int, "CascadeVisual");

	public ShaderVar PCFLoopStart = new ShaderVar(ShaderVarType.Int, "PCFLoopStart");

	public ShaderVar PCFLoopEnd = new ShaderVar(ShaderVarType.Int, "PCFLoopEnd");

	public ShaderVar BorderPaddingMin = new ShaderVar(ShaderVarType.Float, "BorderPaddingMin");

	public ShaderVar BorderPaddingMax = new ShaderVar(ShaderVarType.Float, "BorderPaddingMax");

	public ShaderVar Bias = new ShaderVar(ShaderVarType.Float, "Bias");

	public ShaderVar BlurBetweenCascades = new ShaderVar(ShaderVarType.Float, "BlurBetweenCascades");

	public ShaderVar CascadeCountInv = new ShaderVar(ShaderVarType.Float, "CascadeCountInv");

	public ShaderVar TexelSize = new ShaderVar(ShaderVarType.Float, "TexelSize");

	public ShaderVar TexelSizeX = new ShaderVar(ShaderVarType.Float, "TexelSizeX");

	public ShaderVar ShadowMaxDistance = new ShaderVar(ShaderVarType.Float, "ShadowMaxDistance");

	public CSMShaderShadowmapVars()
	{
		Name = "CSMShaderShadowmapVars";
		Init(true, CamScenePos, CamSceneView, LightView, LightDir, CascadeOffsets, CascadeScales, CascadeDepths, CascadeCount, CascadeVisual, PCFLoopStart, PCFLoopEnd, BorderPaddingMin, BorderPaddingMax, Bias, BlurBetweenCascades, CascadeCountInv, TexelSize, TexelSizeX, ShadowMaxDistance);
	}
}
