namespace Vanta.Core.Shaders;

public class OutlineShaderBoneVars : ShaderVarBuffer
{
	public ShaderVar BoneMatrices = new ShaderVar(ShaderVarType.Float3x4, "BoneMatrices", 256);

	public OutlineShaderBoneVars()
	{
		Name = "OutlineBoneVars";
		IsCached = true;
		Init(true, BoneMatrices);
	}
}
