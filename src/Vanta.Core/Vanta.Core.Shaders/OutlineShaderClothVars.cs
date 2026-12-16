namespace Vanta.Core.Shaders;

public class OutlineShaderClothVars : ShaderVarBuffer
{
	public ShaderVar ClothVertices = new ShaderVar(ShaderVarType.Float4, "ClothVertices", 1024);

	public OutlineShaderClothVars()
	{
		Name = "OutlineShaderClothVars";
		IsCached = true;
		Init(true, ClothVertices);
	}
}
