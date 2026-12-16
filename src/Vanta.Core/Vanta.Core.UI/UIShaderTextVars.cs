using Vanta.Core.Shaders;

namespace Vanta.Core.UI;

public class UIShaderTextVars : ShaderVarBuffer
{
	public ShaderVar TextColour = new ShaderVar(ShaderVarType.Float4, "TextColour");

	public ShaderVar TextOffset = new ShaderVar(ShaderVarType.Float2, "TextOffset");

	public ShaderVar TextThreshMinMax = new ShaderVar(ShaderVarType.Float2, "TextThreshMinMax");

	public UIShaderTextVars()
	{
		Name = "UITextVars";
		Init(true, TextColour, TextOffset, TextThreshMinMax);
	}
}
