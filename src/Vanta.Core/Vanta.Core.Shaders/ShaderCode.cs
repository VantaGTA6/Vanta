using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Vanta.Core.Rendering.DirectX;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public abstract class ShaderCode
{
	public string Name;

	public byte[] Bytecode;

	public KeyValuePair<int, ShaderVarBuffer>[] Buffers;

	public KeyValuePair<int, ShaderTexture>[] Textures;

	public KeyValuePair<int, ShaderComputeBuffer>[] ComputeInputs;

	public KeyValuePair<int, ShaderComputeBuffer>[] ComputeOutputs;

	public void InitVars(params ShaderVarBuffer[] buffers)
	{
		Buffers = InitKvpArray(buffers);
	}

	public void InitTextures(params ShaderTexture[] textures)
	{
		Textures = InitKvpArray(textures);
	}

	public void InitComputeInputs(params ShaderComputeBuffer[] buffers)
	{
		ComputeInputs = InitKvpArray(buffers);
	}

	public void InitComputeOutputs(params ShaderComputeBuffer[] buffers)
	{
		ComputeOutputs = InitKvpArray(buffers);
	}

	private KeyValuePair<int, T>[] InitKvpArray<T>(T[] items)
	{
		if (items == null)
		{
			return null;
		}
		List<KeyValuePair<int, T>> list = new List<KeyValuePair<int, T>>();
		for (int i = 0; i < items.Length; i++)
		{
			if (items[i] != null)
			{
				list.Add(new KeyValuePair<int, T>(i, items[i]));
			}
		}
		return list.ToArray();
	}

	public abstract void EnsureShader(Device d);

	public abstract void Dispose();

	public abstract void Begin(DeviceContext c);

	public abstract void End(DeviceContext c);

	public abstract void Bind(DeviceContext c, Buffer b, int slot);

	public abstract void Bind(DeviceContext c, SamplerState s, int slot);

	public abstract void Bind(DeviceContext c, ShaderResourceView v, int slot);

	public abstract void Bind(DeviceContext c, UnorderedAccessView[] v, int slot);

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	protected void Bind(DeviceContext c)
	{
		if (Buffers != null)
		{
			for (int i = 0; i < Buffers.Length; i++)
			{
				KeyValuePair<int, ShaderVarBuffer> keyValuePair = Buffers[i];
				if (keyValuePair.Value.IsDirty)
				{
					keyValuePair.Value.Update(c);
				}
				Bind(c, keyValuePair.Value?.Buffer, keyValuePair.Key);
			}
		}
		if (Textures != null)
		{
			for (int j = 0; j < Textures.Length; j++)
			{
				KeyValuePair<int, ShaderTexture> keyValuePair2 = Textures[j];
				Bind(c, keyValuePair2.Value?.ShaderResourceView, keyValuePair2.Key);
				Bind(c, keyValuePair2.Value?.SamplerState, keyValuePair2.Key);
			}
		}
		if (ComputeInputs != null)
		{
			for (int k = 0; k < ComputeInputs.Length; k++)
			{
				KeyValuePair<int, ShaderComputeBuffer> keyValuePair3 = ComputeInputs[k];
				Bind(c, keyValuePair3.Value?.ShaderResourceView, keyValuePair3.Key);
			}
		}
		if (ComputeOutputs != null)
		{
			for (int l = 0; l < ComputeOutputs.Length; l++)
			{
				KeyValuePair<int, ShaderComputeBuffer> keyValuePair4 = ComputeOutputs[l];
				Bind(c, keyValuePair4.Value?.UnorderedAccessViews, keyValuePair4.Key);
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	protected void Unbind(DeviceContext c)
	{
		if (Buffers != null)
		{
			for (int i = 0; i < Buffers.Length; i++)
			{
				KeyValuePair<int, ShaderVarBuffer> keyValuePair = Buffers[i];
				Bind(c, (Buffer)null, keyValuePair.Key);
			}
		}
		if (Textures != null)
		{
			for (int j = 0; j < Textures.Length; j++)
			{
				KeyValuePair<int, ShaderTexture> keyValuePair2 = Textures[j];
				Bind(c, (SamplerState)null, keyValuePair2.Key);
				Bind(c, (ShaderResourceView)null, keyValuePair2.Key);
			}
		}
		if (ComputeInputs != null)
		{
			for (int k = 0; k < ComputeInputs.Length; k++)
			{
				KeyValuePair<int, ShaderComputeBuffer> keyValuePair3 = ComputeInputs[k];
				Bind(c, (ShaderResourceView)null, keyValuePair3.Key);
			}
		}
		if (ComputeOutputs != null)
		{
			for (int l = 0; l < ComputeOutputs.Length; l++)
			{
				KeyValuePair<int, ShaderComputeBuffer> keyValuePair4 = ComputeOutputs[l];
				Bind(c, GpuBuffer.UAVNull, keyValuePair4.Key);
			}
		}
	}
}
