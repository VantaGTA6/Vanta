namespace Vanta.Core.Shaders;

public class RefractShaderBoneVars : ShaderVarBuffer
{
	public ShaderVar BoneMatrices = new ShaderVar(ShaderVarType.Float3x4, "BoneMatrices", 256);

	public RefractShaderBoneVars()
	{
		Name = "RefractBoneVars";
		IsCached = true;
		Init(true, BoneMatrices);
	}
}
