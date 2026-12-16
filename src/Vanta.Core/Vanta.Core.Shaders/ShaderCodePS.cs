using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class ShaderCodePS : ShaderCode
{
	public PixelShader Shader;

	public override void EnsureShader(Device d)
	{
		if (Shader == null)
		{
			Shader = new PixelShader(d, Bytecode);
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
		c.PixelShader.Set(Shader);
		Bind(c);
	}

	public override void End(DeviceContext c)
	{
		Unbind(c);
		c.PixelShader.Set(null);
	}

	public override void Bind(DeviceContext c, Buffer b, int slot)
	{
		c.PixelShader.SetConstantBuffer(slot, b);
	}

	public override void Bind(DeviceContext c, SamplerState s, int slot)
	{
		// Pixel resources can occupy slots beyond the D3D11 sampler limit (e.g. Texture.Load).
		if ((uint)slot < 16u)
			c.PixelShader.SetSampler(slot, s);
	}

	public override void Bind(DeviceContext c, ShaderResourceView v, int slot)
	{
		c.PixelShader.SetShaderResource(slot, v);
	}

	public override void Bind(DeviceContext c, UnorderedAccessView[] v, int slot)
	{
	}
}
