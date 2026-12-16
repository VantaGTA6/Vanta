using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class HDRShader : Shader
{
	public HDRShaderCommonVars CommonVars = new HDRShaderCommonVars();

	public HDRShaderBlendVars BlendVars = new HDRShaderBlendVars();

	public HDRShaderBloomVars BloomVars = new HDRShaderBloomVars();

	public HDRShaderFinalVars FinalVars = new HDRShaderFinalVars();

	public ShaderCodeCS LumReduce1DCS = CoreShaders.GetCode<ShaderCodeCS>("HDRLumReduce1DCS");

	public ShaderCodeCS LumReduce0DCS = CoreShaders.GetCode<ShaderCodeCS>("HDRLumReduce0DCS");

	public ShaderCodeCS LumBlendCS = CoreShaders.GetCode<ShaderCodeCS>("HDRLumBlendCS");

	public ShaderCodeCS BloomHCS = CoreShaders.GetCode<ShaderCodeCS>("HDRBloomHCS");

	public ShaderCodeCS BloomVCS = CoreShaders.GetCode<ShaderCodeCS>("HDRBloomVCS");

	public ShaderCodeVS CopyVS = CoreShaders.GetCode<ShaderCodeVS>("HDRCopyVS");

	public ShaderCodePS CopyPS = CoreShaders.GetCode<ShaderCodePS>("HDRCopyPS");

	public ShaderCodeVS FinalVS = CoreShaders.GetCode<ShaderCodeVS>("HDRFinalVS");

	public ShaderCodePS FinalPS = CoreShaders.GetCode<ShaderCodePS>("HDRFinalPS");

	public HDRShader()
	{
		Name = "HDRScene";
		VarBuffers[CommonVars.Name] = CommonVars;
		VarBuffers[BlendVars.Name] = BlendVars;
		VarBuffers[BloomVars.Name] = BloomVars;
		VarBuffers[FinalVars.Name] = FinalVars;
		AllCode = new ShaderCode[9] { LumReduce1DCS, LumReduce0DCS, LumBlendCS, BloomHCS, BloomVCS, CopyVS, CopyPS, FinalVS, FinalPS };
		LumReduce1DCS.InitVars(CommonVars);
		LumReduce0DCS.InitVars(CommonVars);
		LumBlendCS.InitVars(BlendVars);
		BloomHCS.InitVars(BloomVars);
		BloomVCS.InitVars(BloomVars);
		CopyPS.InitVars(CommonVars);
		FinalPS.InitVars(FinalVars);
	}

	public override Shader Create()
	{
		return new HDRShader();
	}
}
