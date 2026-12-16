using Vanta.Core.Rendering.DirectX;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class ShaderCodeCS : ShaderCode
{
	public ComputeShader Shader;

	public override void EnsureShader(Device d)
	{
		if (Shader == null)
		{
			Shader = new ComputeShader(d, Bytecode);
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
		c.ComputeShader.Set(Shader);
		Bind(c);
	}

	public override void End(DeviceContext c)
	{
		Unbind(c);
		c.ComputeShader.Set(null);
	}

	public override void Bind(DeviceContext c, Buffer b, int slot)
	{
		c.ComputeShader.SetConstantBuffer(slot, b);
	}

	public override void Bind(DeviceContext c, SamplerState s, int slot)
	{
		c.ComputeShader.SetSampler(slot, s);
	}

	public override void Bind(DeviceContext c, ShaderResourceView v, int slot)
	{
		c.ComputeShader.SetShaderResource(slot, v);
	}

	public override void Bind(DeviceContext c, UnorderedAccessView[] v, int slot)
	{
		c.ComputeShader.SetUnorderedAccessViews(slot, v, GpuBuffer.UAVInitialCounts);
	}
}
