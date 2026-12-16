namespace Vanta.Core.Shaders;

public class OverlayShaderInstVars : ShaderVarBuffer
{
	public ShaderVar WorldViewProj = new ShaderVar(ShaderVarType.Float4x4, "WorldViewProj");

	public ShaderVar WorldView = new ShaderVar(ShaderVarType.Float4x4, "WorldView");

	public ShaderVar World = new ShaderVar(ShaderVarType.Float4x4, "World");

	public ShaderVar LightDir = new ShaderVar(ShaderVarType.Float4, "LightDir");

	public ShaderVar LightAmb = new ShaderVar(ShaderVarType.Float4, "LightAmb");

	public ShaderVar ViewSize = new ShaderVar(ShaderVarType.Float2, "ViewSize");

	public ShaderVar InstanceMode = new ShaderVar(ShaderVarType.UInt, "InstanceMode");

	public ShaderVar TextureMode = new ShaderVar(ShaderVarType.UInt, "TextureMode");

	public OverlayShaderInstVars()
	{
		Name = "OutlineInstVars";
		Init(true, WorldViewProj, WorldView, World, LightDir, LightAmb, ViewSize, InstanceMode, TextureMode);
	}
}
