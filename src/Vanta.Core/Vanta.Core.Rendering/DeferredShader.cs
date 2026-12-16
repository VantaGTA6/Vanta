using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class DeferredShader : Shader
{
	public DeferredShaderSSAOConsts SSAOConsts = new DeferredShaderSSAOConsts();

	public DeferredShaderSSAOVars SSAOVars = new DeferredShaderSSAOVars();

	public DeferredShaderSSAAVars SSAAVars = new DeferredShaderSSAAVars();

	public DeferredShaderSSRVars SSRVars = new DeferredShaderSSRVars();

	public DeferredShaderHiZVars HiZVars = new DeferredShaderHiZVars();

	public ShaderCodePS HiZLinPS = CoreShaders.GetCode<ShaderCodePS>("DeferredHiZLinPS");

	public ShaderCodePS HiZMipPS = CoreShaders.GetCode<ShaderCodePS>("DeferredHiZMipPS");

	public ShaderCodeVS SSAOVS = CoreShaders.GetCode<ShaderCodeVS>("DeferredSSAOVS");

	public ShaderCodePS SSAOPSMain = CoreShaders.GetCode<ShaderCodePS>("DeferredSSAOPSMain");

	public ShaderCodePS SSAOPSMainMS = CoreShaders.GetCode<ShaderCodePS>("DeferredSSAOPSMainMS");

	public ShaderCodePS SSAOPSBlur = CoreShaders.GetCode<ShaderCodePS>("DeferredSSAOPSBlur");

	public ShaderCodeVS SSAAVS = CoreShaders.GetCode<ShaderCodeVS>("DeferredSSAAVS");

	public ShaderCodePS SSAAPS = CoreShaders.GetCode<ShaderCodePS>("DeferredSSAAPS");

	public ShaderCodePS SSRBlurHPS = CoreShaders.GetCode<ShaderCodePS>("DeferredSSRBlurHPS");

	public ShaderCodePS SSRBlurVPS = CoreShaders.GetCode<ShaderCodePS>("DeferredSSRBlurVPS");

	public ShaderCodeVS SSRMainVS = CoreShaders.GetCode<ShaderCodeVS>("DeferredSSRMainVS");

	public ShaderCodePS SSRMainPS = CoreShaders.GetCode<ShaderCodePS>("DeferredSSRMainPS");

	public ShaderCodePS SSRFinalPS = CoreShaders.GetCode<ShaderCodePS>("DeferredSSRFinalPS");

	public DeferredShader()
	{
		Name = "DeferredScene";
		VarBuffers[SSAOConsts.Name] = SSAOConsts;
		VarBuffers[SSAOVars.Name] = SSAOVars;
		VarBuffers[SSAAVars.Name] = SSAAVars;
		VarBuffers[SSRVars.Name] = SSRVars;
		VarBuffers[HiZVars.Name] = HiZVars;
		AllCode = new ShaderCode[13]
		{
			HiZLinPS, HiZMipPS, SSAOVS, SSAOPSMain, SSAOPSMainMS, SSAOPSBlur, SSAAVS, SSAAPS, SSRBlurHPS, SSRBlurVPS,
			SSRMainVS, SSRMainPS, SSRFinalPS
		};
		SSAOPSMain.InitVars(SSAOConsts, SSAOVars);
		SSAOPSMainMS.InitVars(SSAOConsts, SSAOVars);
		SSAOPSBlur.InitVars(SSAOConsts, SSAOVars);
		SSAAPS.InitVars(SSAAVars);
		SSRMainPS.InitVars(SSRVars);
		HiZLinPS.InitVars(HiZVars);
	}

	public override Shader Create()
	{
		return new DeferredShader();
	}
}
