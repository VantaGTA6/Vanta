namespace Vanta.Core.Shaders;

public class DefaultShaderClothVars : ShaderVarBuffer
{
	public ShaderVar ClothVertices = new ShaderVar(ShaderVarType.Float4, "ClothVertices", 1024);

	public DefaultShaderClothVars()
	{
		Name = "DefaultShaderClothVars";
		IsCached = true;
		Init(true, ClothVertices);
	}
}
