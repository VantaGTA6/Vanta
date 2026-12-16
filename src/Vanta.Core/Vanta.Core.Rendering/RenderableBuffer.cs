using Vanta.Core.Rendering.DirectX;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class RenderableBuffer
{
	public GpuBuffer Buffer;

	public int StructSize;

	public int StructLayout;

	public int Capacity;

	public int Count;

	public byte[] Data;

	public void Load(Device d)
	{
		if (StructSize != 0 && Capacity != 0)
		{
			if (Data != null)
			{
				Buffer = new GpuSBuffer<byte>(d, Data, StructSize, Capacity);
			}
			else
			{
				Buffer = new GpuCBuffer<byte>(d, StructSize, Capacity);
			}
		}
	}

	public void Unload()
	{
		if (Buffer != null)
		{
			Buffer.Dispose();
			Buffer = null;
		}
	}

	public void Update(DeviceContext c, byte[] data, int count)
	{
		if (Buffer != null)
		{
			Buffer.Update(c, data, count);
			Count = count;
		}
	}
}
