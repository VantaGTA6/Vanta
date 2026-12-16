using Vanta.Core.Engine;

namespace Vanta.Core.Shaders;

public struct ShaderConfig
{
	public Shader Shader;

	public ShaderState State;

	public ShaderBucket Bucket;

	public DataBag2 Inputs;

	public static ShaderConfig Default => new ShaderConfig
	{
		Shader = CoreShaders.Get<DefaultShader>(),
		State = ShaderState.Solid,
		Bucket = ShaderBucket.Solid
	};
}
