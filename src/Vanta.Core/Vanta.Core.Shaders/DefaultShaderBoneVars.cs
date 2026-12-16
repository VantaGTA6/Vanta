namespace Vanta.Core.Shaders;

public class DefaultShaderBoneVars : ShaderVarBuffer
{
	public ShaderVar BoneMatrices = new ShaderVar(ShaderVarType.Float3x4, "BoneMatrices", 256);

	public DefaultShaderBoneVars()
	{
		Name = "DefaultShaderBoneVars";
		IsCached = true;
		Init(true, BoneMatrices);
	}
}
