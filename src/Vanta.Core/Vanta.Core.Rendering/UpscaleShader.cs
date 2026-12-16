using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class UpscaleShader : Shader
{
	public ShaderCodeVS UpscaleVS = CoreShaders.GetCode<ShaderCodeVS>("UpscaleVS");

	public ShaderCodePS UpscalePS = CoreShaders.GetCode<ShaderCodePS>("UpscalePS");

	public UpscaleShader()
	{
		Name = "Upscale";
		AllCode = new ShaderCode[2] { UpscaleVS, UpscalePS };
	}

	public override Shader Create()
	{
		return new UpscaleShader();
	}
}
