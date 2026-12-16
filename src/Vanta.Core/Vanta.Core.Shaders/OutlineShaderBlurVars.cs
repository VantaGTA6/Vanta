namespace Vanta.Core.Shaders;

public class OutlineShaderBlurVars : ShaderVarBuffer
{
	public ShaderVar OutlineColour = new ShaderVar(ShaderVarType.Float4, "OutlineColour");

	public ShaderVar FillColour = new ShaderVar(ShaderVarType.Float4, "FillColour");

	public ShaderVar StepDirectionX = new ShaderVar(ShaderVarType.Int, "StepDirectionX");

	public ShaderVar StepDirectionY = new ShaderVar(ShaderVarType.Int, "StepDirectionY");

	public ShaderVar Stage = new ShaderVar(ShaderVarType.Int, "Stage");

	public ShaderVar Width = new ShaderVar(ShaderVarType.Int, "Width");

	public OutlineShaderBlurVars()
	{
		Name = "OutlineBlurVars";
		Init(true, OutlineColour, FillColour, StepDirectionX, StepDirectionY, Stage, Width);
	}
}
