using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class ShaderCodeHS : ShaderCode
{
	public HullShader Shader;

	public override void EnsureShader(Device d)
	{
		if (Shader == null)
		{
			Shader = new HullShader(d, Bytecode);
		}
	}

	public override void Dispose()
	{
		if (Shader != null)
		{
			Shader.Dispose();
			Shader = null;
		}
	}

	public override void Begin(DeviceContext c)
	{
		c.HullShader.Set(Shader);
		Bind(c);
	}

	public override void End(DeviceContext c)
	{
		Unbind(c);
		c.HullShader.Set(null);
	}

	public override void Bind(DeviceContext c, Buffer b, int slot)
	{
		c.HullShader.SetConstantBuffer(slot, b);
	}

	public override void Bind(DeviceContext c, SamplerState s, int slot)
	{
		c.HullShader.SetSampler(slot, s);
	}

	public override void Bind(DeviceContext c, ShaderResourceView v, int slot)
	{
		c.HullShader.SetShaderResource(slot, v);
	}

	public override void Bind(DeviceContext c, UnorderedAccessView[] v, int slot)
	{
	}
}
