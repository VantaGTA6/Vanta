namespace Vanta.Core.Shaders;

public class AtmosphereShaderVars : ShaderVarBuffer
{
	public ShaderVar World = new ShaderVar(ShaderVarType.Float4x4, "World");

	public ShaderVar WorldInv = new ShaderVar(ShaderVarType.Float4x4, "WorldInv");

	public ShaderVar WorldView = new ShaderVar(ShaderVarType.Float4x4, "WorldView");

	public ShaderVar WorldViewProj = new ShaderVar(ShaderVarType.Float4x4, "WorldViewProj");

	public ShaderVar ViewProjInv = new ShaderVar(ShaderVarType.Float4x4, "ViewProjInv");

	public ShaderVar AtmoParams = new ShaderVar(typeof(AtmosphereShaderParams), "AtmoParams");

	public AtmosphereShaderVars()
	{
		Name = "AtmosphereVars";
		Init(true, World, WorldInv, WorldView, WorldViewProj, ViewProjInv, AtmoParams);
	}
}
