using Vanta.Core.Shaders;

namespace Vanta.Core.UI;

public class UIShaderVars : ShaderVarBuffer
{
	public ShaderVar WorldViewProj = new ShaderVar(ShaderVarType.Float4x4, "WorldViewProj");

	public ShaderVar ControlPosition = new ShaderVar(ShaderVarType.Float4, "ControlPosition");

	public ShaderVar ControlSize = new ShaderVar(ShaderVarType.Float4, "ControlSize");

	public ShaderVar BackColour = new ShaderVar(ShaderVarType.Float4, "BackColour");

	public ShaderVar GradColourX = new ShaderVar(ShaderVarType.Float4, "GradColourX");

	public ShaderVar GradColourY = new ShaderVar(ShaderVarType.Float4, "GradColourY");

	public ShaderVar TextureUVOffsetScale = new ShaderVar(ShaderVarType.Float4, "TextureUVOffsetScale");

	public ShaderVar TextureThreshMinMax = new ShaderVar(ShaderVarType.Float2, "TextureThreshMinMax");

	public ShaderVar TextureMode = new ShaderVar(ShaderVarType.UInt, "TextureMode");

	public ShaderVar FinalAlpha = new ShaderVar(ShaderVarType.Float, "FinalAlpha");

	public UIShaderVars()
	{
		Name = "UIVars";
		Init(true, WorldViewProj, ControlPosition, ControlSize, BackColour, GradColourX, GradColourY, TextureUVOffsetScale, TextureThreshMinMax, TextureMode, FinalAlpha);
	}
}
