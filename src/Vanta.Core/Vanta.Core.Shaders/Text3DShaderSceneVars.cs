namespace Vanta.Core.Shaders;

public class Text3DShaderSceneVars : ShaderVarBuffer
{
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

	public ShaderVar SceneUnused1 = new ShaderVar(ShaderVarType.UInt, "SceneUnused1");

	public ShaderVar SceneUnused2 = new ShaderVar(ShaderVarType.UInt, "SceneUnused2");

	public ShaderVar SceneUnused3 = new ShaderVar(ShaderVarType.UInt, "SceneUnused3");

	public Text3DShaderSceneVars()
	{
		Name = "Text3DShaderSceneVars";
		Init(true, LightDir, LightDirColour, LightDirAmbient, LightAmbColour1, LightAmbColour2, LightAmbColour3, LightAmbColour4, LightAmbBasisX, LightAmbBasisY, LightAmbBasisZ, EnableShadows, SceneUnused1, SceneUnused2, SceneUnused3);
	}
}
