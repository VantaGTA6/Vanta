namespace Vanta.Core.Shaders;

public class RefractShaderInstVars : ShaderVarBuffer
{
	public ShaderVar World = new ShaderVar(ShaderVarType.Float4x4, "World");

	public ShaderVar WorldView = new ShaderVar(ShaderVarType.Float4x4, "WorldView");

	public ShaderVar WorldViewProj = new ShaderVar(ShaderVarType.Float4x4, "WorldViewProj");

	public ShaderVar RescaleNormals = new ShaderVar(ShaderVarType.UInt, "RescaleNormals");

	public ShaderVar DoubleSided = new ShaderVar(ShaderVarType.UInt, "DoubleSided");

	public ShaderVar UseColourMap = new ShaderVar(ShaderVarType.UInt, "UseColourMap");

	public ShaderVar UseDirectionMap = new ShaderVar(ShaderVarType.UInt, "UseDirectionMap");

	public ShaderVar UseNormalMap = new ShaderVar(ShaderVarType.UInt, "UseNormalMap");

	public ShaderVar UseSurfaceMap = new ShaderVar(ShaderVarType.UInt, "UseSurfaceMap");

	public ShaderVar UseSkeleton = new ShaderVar(ShaderVarType.UInt, "UseSkeleton");

	public ShaderVar UseBone = new ShaderVar(ShaderVarType.UInt, "UseBone");

	public ShaderVar NormalsSource = new ShaderVar(ShaderVarType.UInt, "NormalsSource");

	public ShaderVar NormalsMode = new ShaderVar(ShaderVarType.UInt, "NormalsMode");

	public ShaderVar RefractMode = new ShaderVar(ShaderVarType.UInt, "RefractMode");

	public ShaderVar RefractiveIndex = new ShaderVar(ShaderVarType.Float, "RefractiveIndex");

	public ShaderVar RefractAbsorption = new ShaderVar(ShaderVarType.Float4, "RefractAbsorption");

	public ShaderVar RefractEdgeBlend = new ShaderVar(ShaderVarType.Float, "RefractEdgeBlend");

	public ShaderVar WaterFlowUVSource = new ShaderVar(ShaderVarType.UInt, "WaterFlowUVSource");

	public ShaderVar WaterRippleUVScale = new ShaderVar(ShaderVarType.Float, "WaterRippleUVScale");

	public ShaderVar WaterRippleHeight = new ShaderVar(ShaderVarType.Float, "WaterRippleHeight");

	public ShaderVar WaterRippleSize = new ShaderVar(ShaderVarType.Float3, "WaterRippleSize");

	public ShaderVar WaterRippleSpeed = new ShaderVar(ShaderVarType.Float, "WaterRippleSpeed");

	public ShaderVar WaterFlowUVScaleOffset = new ShaderVar(ShaderVarType.Float4, "WaterFlowUVScaleOffset");

	public ShaderVar WaterFlowTextureMaskX = new ShaderVar(ShaderVarType.Float4, "WaterFlowTextureMaskX");

	public ShaderVar WaterFlowTextureMaskY = new ShaderVar(ShaderVarType.Float4, "WaterFlowTextureMaskY");

	public RefractShaderInstVars()
	{
		Name = "RefractInstVars";
		Init(true, World, WorldView, WorldViewProj, RescaleNormals, DoubleSided, UseColourMap, UseDirectionMap, UseNormalMap, UseSurfaceMap, UseSkeleton, UseBone, NormalsSource, NormalsMode, RefractMode, RefractiveIndex, RefractAbsorption, RefractEdgeBlend, WaterFlowUVSource, WaterRippleUVScale, WaterRippleHeight, WaterRippleSize, WaterRippleSpeed, WaterFlowUVScaleOffset, WaterFlowTextureMaskX, WaterFlowTextureMaskY);
	}
}
