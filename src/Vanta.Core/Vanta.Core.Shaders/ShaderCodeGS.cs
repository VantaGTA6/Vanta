using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class ShaderCodeGS : ShaderCode
{
	public GeometryShader Shader;

	public override void EnsureShader(Device d)
	{
		if (Shader == null)
		{
			Shader = new GeometryShader(d, Bytecode);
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
		c.GeometryShader.Set(Shader);
		Bind(c);
	}

	public override void End(DeviceContext c)
	{
		Unbind(c);
		c.GeometryShader.Set(null);
	}

	public override void Bind(DeviceContext c, Buffer b, int slot)
	{
		c.GeometryShader.SetConstantBuffer(slot, b);
	}

	public override void Bind(DeviceContext c, SamplerState s, int slot)
	{
		c.GeometryShader.SetSampler(slot, s);
	}

	public override void Bind(DeviceContext c, ShaderResourceView v, int slot)
	{
		c.GeometryShader.SetShaderResource(slot, v);
	}

	public override void Bind(DeviceContext c, UnorderedAccessView[] v, int slot)
	{
	}
}
