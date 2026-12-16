using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class HDRShaderCommonVars : ShaderVarBuffer
{
	public ShaderVar DimX = new ShaderVar(ShaderVarType.UInt, "dimx");

	public ShaderVar DimY = new ShaderVar(ShaderVarType.UInt, "dimy");

	public ShaderVar Width = new ShaderVar(ShaderVarType.UInt, "Width");

	public ShaderVar Height = new ShaderVar(ShaderVarType.UInt, "Height");

	public HDRShaderCommonVars()
	{
		Name = "HDRCommonVars";
		Init(true, DimX, DimY, Width, Height);
	}
}
