namespace Vanta.Core.Shaders;

public class CloudShaderSceneVars : ShaderVarBuffer
{
	public ShaderVar ViewProjInv = new ShaderVar(ShaderVarType.Float4x4, "ViewProjInv");

	public ShaderVar ProjInv = new ShaderVar(ShaderVarType.Float4x4, "ProjInv");

	public ShaderVar LightDir = new ShaderVar(ShaderVarType.Float4, "LightDir");

	public ShaderVar LightDirColour = new ShaderVar(ShaderVarType.Float4, "LightDirColour");

	public ShaderVar LightDirAmbient = new ShaderVar(ShaderVarType.Float4, "LightDirAmbient");

	public ShaderVar LightAmbColour1 = new ShaderVar(ShaderVarType.Float4, "LightAmbColour1");

	public ShaderVar LightAmbColour2 = new ShaderVar(ShaderVarType.Float4, "LightAmbColour2");

	public ShaderVar LightAmbColour3 = new ShaderVar(ShaderVarType.Float4, "LightAmbColour3");

	public ShaderVar LightAmbColour4 = new ShaderVar(ShaderVarType.Float4, "LightAmbColour4");

	public ShaderVar LightAmbBasisX = new ShaderVar(ShaderVarType.Float4, "LightAmbBasisX");

	public ShaderVar LightAmbBasisY = new ShaderVar(ShaderVarType.Float4, "LightAmbBasisY");

	public ShaderVar LightAmbBasisZ = new ShaderVar(ShaderVarType.Float4, "LightAmbBasisZ");

	public ShaderVar EnableShadows = new ShaderVar(ShaderVarType.UInt, "EnableShadows");

	public ShaderVar EnableEnvMap = new ShaderVar(ShaderVarType.UInt, "EnableEnvMap");

	public ShaderVar SampleCount = new ShaderVar(ShaderVarType.UInt, "SampleCount");

	public ShaderVar Unused1 = new ShaderVar(ShaderVarType.UInt, "Unused1");

	public CloudShaderSceneVars()
	{
		Name = "CloudSceneVars";
		Init(true, ViewProjInv, ProjInv, LightDir, LightDirColour, LightDirAmbient, LightAmbColour1, LightAmbColour2, LightAmbColour3, LightAmbColour4, LightAmbBasisX, LightAmbBasisY, LightAmbBasisZ, EnableShadows, EnableEnvMap, SampleCount, Unused1);
	}
}
