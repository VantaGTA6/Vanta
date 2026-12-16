namespace Vanta.Core.Shaders;

public class LightShaderSceneVars : ShaderVarBuffer
{
	public ShaderVar ViewProj = new ShaderVar(ShaderVarType.Float4x4, "ViewProj");

	public ShaderVar ViewProjInv = new ShaderVar(ShaderVarType.Float4x4, "ViewProjInv");

	public ShaderVar CameraPos = new ShaderVar(ShaderVarType.Float4, "CameraPos");

	public ShaderVar EnableShadows = new ShaderVar(ShaderVarType.UInt, "EnableShadows");

	public ShaderVar EnableEnvMap = new ShaderVar(ShaderVarType.UInt, "EnableEnvMap");

	public ShaderVar EnablePad0 = new ShaderVar(ShaderVarType.UInt, "EnablePad0");

	public ShaderVar EnablePad1 = new ShaderVar(ShaderVarType.UInt, "EnablePad1");

	public ShaderVar SSAOOffset = new ShaderVar(ShaderVarType.Float2, "SSAOOffset");

	public ShaderVar SampleCount = new ShaderVar(ShaderVarType.UInt, "SampleCount");

	public ShaderVar SampleMult = new ShaderVar(ShaderVarType.Float, "SampleMult");

	public LightShaderSceneVars()
	{
		Name = "LightShaderSceneVars";
		Init(true, ViewProj, ViewProjInv, CameraPos, EnableShadows, EnableEnvMap, EnablePad0, EnablePad1, SSAOOffset, SampleCount, SampleMult);
	}
}
