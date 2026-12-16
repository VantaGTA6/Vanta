namespace Vanta.Core.Shaders;

public class OutlineShaderInstVars : ShaderVarBuffer
{
	public ShaderVar WorldViewProj = new ShaderVar(ShaderVarType.Float4x4, "WorldViewProj");

	public ShaderVar MeshTransform = new ShaderVar(ShaderVarType.Float3x4, "MeshTransform");

	public ShaderVar UseSkeleton = new ShaderVar(ShaderVarType.UInt, "UseSkeleton");

	public ShaderVar UseBone = new ShaderVar(ShaderVarType.UInt, "UseBone");

	public ShaderVar UseLightType = new ShaderVar(ShaderVarType.UInt, "UseLightType");

	public ShaderVar UseInstanceBuffer = new ShaderVar(ShaderVarType.UInt, "UseInstanceBuffer");

	public ShaderVar MeshTransformMode = new ShaderVar(ShaderVarType.UInt, "MeshTransformMode");

	public ShaderVar MeshSkinMode = new ShaderVar(ShaderVarType.UInt, "MeshSkinMode");

	public ShaderVar MeshIsSkin = new ShaderVar(ShaderVarType.UInt, "MeshIsSkin");

	public ShaderVar InstUnused1 = new ShaderVar(ShaderVarType.UInt, "InstUnused1");

	public ShaderVar LightPosition = new ShaderVar(ShaderVarType.Float3, "LightPosition");

	public ShaderVar LightRange = new ShaderVar(ShaderVarType.Float, "LightRange");

	public ShaderVar LightDirection = new ShaderVar(ShaderVarType.Float3, "LightDirection");

	public ShaderVar LightExtent = new ShaderVar(ShaderVarType.Float, "LightExtent");

	public ShaderVar LightTangentX = new ShaderVar(ShaderVarType.Float3, "LightTangentX");

	public ShaderVar LightAngle1 = new ShaderVar(ShaderVarType.Float, "LightAngle1");

	public ShaderVar LightTangentY = new ShaderVar(ShaderVarType.Float3, "LightTangentY");

	public ShaderVar LightAngle2 = new ShaderVar(ShaderVarType.Float, "LightAngle2");

	public OutlineShaderInstVars()
	{
		Name = "OutlineInstVars";
		Init(true, WorldViewProj, MeshTransform, UseSkeleton, UseBone, UseLightType, UseInstanceBuffer, MeshTransformMode, MeshSkinMode, MeshIsSkin, InstUnused1, LightPosition, LightRange, LightDirection, LightExtent, LightTangentX, LightAngle1, LightTangentY, LightAngle2);
	}
}
