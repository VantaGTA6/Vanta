using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class HDRShaderFinalVars : ShaderVarBuffer
{
	public ShaderVar InvPixelCount = new ShaderVar(ShaderVarType.Float, "InvPixelCount");

	public ShaderVar LuminanceMin = new ShaderVar(ShaderVarType.Float, "LuminanceMin");

	public ShaderVar LuminanceMax = new ShaderVar(ShaderVarType.Float, "LuminanceMax");

	public ShaderVar BloomAmount = new ShaderVar(ShaderVarType.Float, "BloomAmount");

	public ShaderVar FlareAmount = new ShaderVar(ShaderVarType.Float, "FlareAmount");

	public ShaderVar FlareThreshold = new ShaderVar(ShaderVarType.Float, "FlareThreshold");

	public ShaderVar FlareCount = new ShaderVar(ShaderVarType.UInt, "FlareCount");

	public ShaderVar TonemapMode = new ShaderVar(ShaderVarType.UInt, "TonemapMode");

	public ShaderVar FlareColours = new ShaderVar(ShaderVarType.Float4, "FlareColours", 8);

	public ShaderVar FlareParams = new ShaderVar(ShaderVarType.Float4, "FlareParams", 8);

	public HDRShaderFinalVars()
	{
		Name = "HDRFinalVars";
		Init(true, InvPixelCount, LuminanceMin, LuminanceMax, BloomAmount, FlareAmount, FlareThreshold, FlareCount, TonemapMode, FlareColours, FlareParams);
	}
}
