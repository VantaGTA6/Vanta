namespace Vanta.Core.Shaders;

public class Text3DShaderInstVars : ShaderVarBuffer
{
	public ShaderVar WorldViewProj = new ShaderVar(ShaderVarType.Float4x4, "WorldViewProj");

	public ShaderVar WorldView = new ShaderVar(ShaderVarType.Float4x4, "WorldView");

	public ShaderVar World = new ShaderVar(ShaderVarType.Float4x4, "World");

	public Text3DShaderInstVars()
	{
		Name = "Text3DShaderInstVars";
		Init(true, WorldViewProj, WorldView, World);
	}
}
