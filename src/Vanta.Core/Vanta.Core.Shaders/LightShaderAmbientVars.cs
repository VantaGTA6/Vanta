namespace Vanta.Core.Shaders;

public class LightShaderAmbientVars : LightShaderSceneVars
{
	public ShaderVar Colour1 = new ShaderVar(ShaderVarType.Float4, "Colour1");

	public ShaderVar Colour2 = new ShaderVar(ShaderVarType.Float4, "Colour2");

	public ShaderVar Colour3 = new ShaderVar(ShaderVarType.Float4, "Colour3");

	public ShaderVar Colour4 = new ShaderVar(ShaderVarType.Float4, "Colour4");

	public ShaderVar BasisX = new ShaderVar(ShaderVarType.Float4, "BasisX");

	public ShaderVar BasisY = new ShaderVar(ShaderVarType.Float4, "BasisY");

	public ShaderVar BasisZ = new ShaderVar(ShaderVarType.Float4, "BasisZ");

	public LightShaderAmbientVars()
	{
		Name = "LightShaderAmbientVars";
		Init(true, ViewProj, ViewProjInv, CameraPos, EnableShadows, EnableEnvMap, EnablePad0, EnablePad1, SSAOOffset, SampleCount, SampleMult, Colour1, Colour2, Colour3, Colour4, BasisX, BasisY, BasisZ);
	}
}
