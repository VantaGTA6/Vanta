namespace Vanta.Core.Shaders;

public class BackgroundShaderVars : ShaderVarBuffer
{
	public ShaderVar ViewProj = new ShaderVar(ShaderVarType.Float4x4, "ViewProj");

	public BackgroundShaderVars()
	{
		Name = "BackgroundVars";
		Init(true, ViewProj);
	}
}
