namespace Vanta.Core.Shaders;

public class RefractShaderSceneVars : ShaderVarBuffer
{
	public ShaderVar View = new ShaderVar(ShaderVarType.Float4x4, "View");

	public ShaderVar ViewProj = new ShaderVar(ShaderVarType.Float4x4, "ViewProj");

	public ShaderVar ViewProjInv = new ShaderVar(ShaderVarType.Float4x4, "ViewProjInv");

	public ShaderVar ProjInv = new ShaderVar(ShaderVarType.Float4x4, "ProjInv");

	public ShaderVar Proj = new ShaderVar(ShaderVarType.Float4x4, "Proj");

	public ShaderVar AtmoRel = new ShaderVar(ShaderVarType.Float4x4, "AtmoRel");

	public ShaderVar AtmoParams = new ShaderVar(typeof(AtmosphereShaderParams), "AtmoParams");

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

	public ShaderVar Unused1 = new ShaderVar(ShaderVarType.UInt, "SceneUnused1");

	public ShaderVar SceneWidth = new ShaderVar(ShaderVarType.UInt, "SceneWidth");

	public ShaderVar SceneHeight = new ShaderVar(ShaderVarType.UInt, "SceneHeight");

	public ShaderVar SceneWidthInv = new ShaderVar(ShaderVarType.Float, "SceneWidthInv");

	public ShaderVar SceneHeightInv = new ShaderVar(ShaderVarType.Float, "SceneHeightInv");

	public ShaderVar SceneCameraPos = new ShaderVar(ShaderVarType.Float3, "SceneCameraPos");

	public ShaderVar AnimTime = new ShaderVar(ShaderVarType.Float, "AnimTime");

	public ShaderVar AnimTimePhase = new ShaderVar(ShaderVarType.Float4, "AnimTimePhase");

	public RefractShaderSceneVars()
	{
		Name = "RefractSceneVars";
		Init(true, View, ViewProj, ViewProjInv, ProjInv, Proj, AtmoRel, AtmoParams, LightDir, LightDirColour, LightDirAmbient, LightAmbColour1, LightAmbColour2, LightAmbColour3, LightAmbColour4, LightAmbBasisX, LightAmbBasisY, LightAmbBasisZ, EnableShadows, EnableEnvMap, SampleCount, Unused1, SceneWidth, SceneHeight, SceneWidthInv, SceneHeightInv, SceneCameraPos, AnimTime, AnimTimePhase);
	}
}
