using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class ShaderCodeDS : ShaderCode
{
	public DomainShader Shader;

	public override void EnsureShader(Device d)
	{
		if (Shader == null)
		{
			Shader = new DomainShader(d, Bytecode);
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
		c.DomainShader.Set(Shader);
		Bind(c);
	}

	public override void End(DeviceContext c)
	{
		Unbind(c);
		c.DomainShader.Set(null);
	}

	public override void Bind(DeviceContext c, Buffer b, int slot)
	{
		c.DomainShader.SetConstantBuffer(slot, b);
	}

	public override void Bind(DeviceContext c, SamplerState s, int slot)
	{
		c.DomainShader.SetSampler(slot, s);
	}

	public override void Bind(DeviceContext c, ShaderResourceView v, int slot)
	{
		c.DomainShader.SetShaderResource(slot, v);
	}

	public override void Bind(DeviceContext c, UnorderedAccessView[] v, int slot)
	{
	}
}
