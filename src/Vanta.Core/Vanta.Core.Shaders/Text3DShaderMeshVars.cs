namespace Vanta.Core.Shaders;

public class Text3DShaderMeshVars : ShaderVarBuffer
{
	public ShaderVar TextColourTint = new ShaderVar(ShaderVarType.Float4, "TextColourTint");

	public ShaderVar TextSurfaceParams = new ShaderVar(ShaderVarType.Float4, "TextSurfaceParams");

	public ShaderVar TextSurfaceIrradiance = new ShaderVar(ShaderVarType.Float4, "TextSurfaceIrradiance");

	public Text3DShaderMeshVars()
	{
		Name = "Text3DShaderMeshVars";
		Init(true, TextColourTint, TextSurfaceParams, TextSurfaceIrradiance);
	}
}
