namespace Vanta.Core.Shaders;

public class BillboardShaderSceneVars : ShaderVarBuffer
{
	public ShaderVar WindTime = new ShaderVar(ShaderVarType.Float, "WindTime");

	public ShaderVar WindAnimX = new ShaderVar(ShaderVarType.Float, "WindAnimX");

	public ShaderVar WindAnimY = new ShaderVar(ShaderVarType.Float, "WindAnimY");

	public ShaderVar WindAngle = new ShaderVar(ShaderVarType.Float, "WindAngle");

	public ShaderVar WindStrength = new ShaderVar(ShaderVarType.Float, "WindStrength");

	public ShaderVar WindEnabled = new ShaderVar(ShaderVarType.UInt, "WindEnabled");

	public ShaderVar WindPad1 = new ShaderVar(ShaderVarType.UInt, "WindPad1");

	public ShaderVar WindPad2 = new ShaderVar(ShaderVarType.UInt, "WindPad2");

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

	public ShaderVar RenderMode = new ShaderVar(ShaderVarType.UInt, "RenderMode");

	public ShaderVar RenderModeIndex = new ShaderVar(ShaderVarType.UInt, "RenderModeIndex");

	public ShaderVar RenderTexCoord = new ShaderVar(ShaderVarType.UInt, "RenderTexCoord");

	public BillboardShaderSceneVars()
	{
		Name = "BillboardSceneVars";
		Init(true, WindTime, WindAnimX, WindAnimY, WindAngle, WindStrength, WindEnabled, WindPad1, WindPad2, LightDir, LightDirColour, LightDirAmbient, LightAmbColour1, LightAmbColour2, LightAmbColour3, LightAmbColour4, LightAmbBasisX, LightAmbBasisY, LightAmbBasisZ, EnableShadows, RenderMode, RenderModeIndex, RenderTexCoord);
	}
}
