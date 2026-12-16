namespace Vanta.Core.Shaders;

public class BillboardShaderMeshVars : ShaderVarBuffer
{
	public ShaderVar BillboardSize = new ShaderVar(ShaderVarType.Float2, "BillboardSize");

	public ShaderVar BillboardCenter = new ShaderVar(ShaderVarType.Float2, "BillboardCenter");

	public ShaderVar BillboardUVMin = new ShaderVar(ShaderVarType.Float2, "BillboardUVMin");

	public ShaderVar BillboardUVMax = new ShaderVar(ShaderVarType.Float2, "BillboardUVMax");

	public ShaderVar BillboardCount = new ShaderVar(ShaderVarType.Float, "BillboardCount");

	public ShaderVar BillboardSlice = new ShaderVar(ShaderVarType.Float, "BillboardSlice");

	public ShaderVar BillboardMode = new ShaderVar(ShaderVarType.UInt, "BillboardMode");

	public ShaderVar TextureStatus = new ShaderVar(ShaderVarType.UInt, "TextureStatus");

	public BillboardShaderMeshVars()
	{
		Name = "BillboardShaderMeshVars";
		Init(true, BillboardSize, BillboardCenter, BillboardUVMin, BillboardUVMax, BillboardCount, BillboardSlice, BillboardMode, TextureStatus);
	}
}
