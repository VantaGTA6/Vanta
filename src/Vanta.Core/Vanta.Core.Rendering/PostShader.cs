using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class PostShader : Shader
{
	public PostShaderMSVars MSVars = new PostShaderMSVars();

	public ShaderCodePS BlendPS = CoreShaders.GetCode<ShaderCodePS>("PostBlendPS");

	public ShaderCodePS BlendPSMS = CoreShaders.GetCode<ShaderCodePS>("PostBlendPSMS");

	public PostShader()
	{
		Name = "PostScene";
		VarBuffers[MSVars.Name] = MSVars;
		AllCode = new ShaderCode[2] { BlendPS, BlendPSMS };
		BlendPSMS.InitVars(MSVars);
	}

	public override Shader Create()
	{
		return new PostShader();
	}
}
