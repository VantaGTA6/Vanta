namespace Vanta.Core.Shaders;

public class LightShaderInstVars : ShaderVarBuffer
{
	public ShaderVar ViewProj = new ShaderVar(ShaderVarType.Float4x4, "ViewProj");

	public ShaderVar ViewProjInv = new ShaderVar(ShaderVarType.Float4x4, "ViewProjInv");

	public ShaderVar Position = new ShaderVar(ShaderVarType.Float3, "Position");

	public ShaderVar Intensity = new ShaderVar(ShaderVarType.Float, "Intensity");

	public ShaderVar Colour = new ShaderVar(ShaderVarType.Float3, "Colour");

	public ShaderVar Range = new ShaderVar(ShaderVarType.Float, "Range");

	public ShaderVar Direction = new ShaderVar(ShaderVarType.Float3, "Direction");

	public ShaderVar Power = new ShaderVar(ShaderVarType.Float, "Power");

	public ShaderVar TangentX = new ShaderVar(ShaderVarType.Float3, "TangentX");

	public ShaderVar Angle1 = new ShaderVar(ShaderVarType.Float, "Angle1");

	public ShaderVar TangentY = new ShaderVar(ShaderVarType.Float3, "TangentY");

	public ShaderVar Angle2 = new ShaderVar(ShaderVarType.Float, "Angle2");

	public ShaderVar Extent = new ShaderVar(ShaderVarType.Float3, "Extent");

	public ShaderVar Type = new ShaderVar(ShaderVarType.UInt, "Type");

	public ShaderVar CullingPlane = new ShaderVar(ShaderVarType.Float4, "CullingPlane");

	public ShaderVar ShadowSampleCount = new ShaderVar(ShaderVarType.UInt, "ShadowSampleCount");

	public ShaderVar ShadowSampleOffset = new ShaderVar(ShaderVarType.Float, "ShadowSampleOffset");

	public ShaderVar ShadowSampleBias = new ShaderVar(ShaderVarType.Float, "ShadowSampleBias");

	public ShaderVar ShadowNearClip = new ShaderVar(ShaderVarType.Float, "ShadowNearClip");

	public LightShaderInstVars()
	{
		Name = "LightShaderInstVars";
		Init(true, ViewProj, ViewProjInv, Position, Intensity, Colour, Range, Direction, Power, TangentX, Angle1, TangentY, Angle2, Extent, Type, CullingPlane, ShadowSampleCount, ShadowSampleOffset, ShadowSampleBias, ShadowNearClip);
	}
}
