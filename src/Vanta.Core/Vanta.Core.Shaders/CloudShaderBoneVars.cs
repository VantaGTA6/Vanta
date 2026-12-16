namespace Vanta.Core.Shaders;

public class CloudShaderBoneVars : ShaderVarBuffer
{
	public ShaderVar BoneMatrices = new ShaderVar(ShaderVarType.Float3x4, "BoneMatrices", 256);

	public CloudShaderBoneVars()
	{
		Name = "CloudBoneVars";
		IsCached = true;
		Init(true, BoneMatrices);
	}
}
