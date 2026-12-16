namespace Vanta.Core.Shaders;

public class LightShaderDirectionalVars : LightShaderSceneVars
{
	public ShaderVar Direction = new ShaderVar(ShaderVarType.Float4, "Direction");

	public ShaderVar Colour = new ShaderVar(ShaderVarType.Float4, "Colour");

	public ShaderVar Ambient = new ShaderVar(ShaderVarType.Float4, "Ambient");

	public LightShaderDirectionalVars()
	{
		Name = "LightShaderDirectionalVars";
		Init(true, ViewProj, ViewProjInv, CameraPos, EnableShadows, EnableEnvMap, EnablePad0, EnablePad1, SSAOOffset, SampleCount, SampleMult, Direction, Colour, Ambient);
	}
}
