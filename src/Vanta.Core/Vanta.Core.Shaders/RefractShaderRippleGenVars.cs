namespace Vanta.Core.Shaders;

public class RefractShaderRippleGenVars : ShaderVarBuffer
{
	public ShaderVar AnimCoord = new ShaderVar(ShaderVarType.Float4, "AnimCoord");

	public ShaderVar AnimDir = new ShaderVar(ShaderVarType.Float4, "AnimDir");

	public ShaderVar TexelSize = new ShaderVar(ShaderVarType.Float4, "TexelSize");

	public ShaderVar Amplitude = new ShaderVar(ShaderVarType.Float4, "Amplitude");

	public RefractShaderRippleGenVars()
	{
		Name = "RefractRippleGenVars";
		Init(true, AnimCoord, AnimDir, TexelSize, Amplitude);
	}
}
