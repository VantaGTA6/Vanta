using System.Runtime.InteropServices;
using SharpDX.DXGI;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering.DirectX;

public class GpuDBuffer<T> : GpuBuffer where T : struct
{
	public GpuDBuffer(SharpDX.Direct3D11.Device device, int count, T[] data = null)
	{
		StructSize = Marshal.SizeOf<T>();
		StructCount = count;
		BufferSize = StructSize * count;
		if (data != null)
		{
			Buffer = Buffer.Create(device, BindFlags.ShaderResource | BindFlags.UnorderedAccess, data, BufferSize, ResourceUsage.Default, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, StructSize);
		}
		else
		{
			Buffer = DXUtility.CreateBuffer(device, BufferSize, ResourceUsage.Default, BindFlags.ShaderResource | BindFlags.UnorderedAccess, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, StructSize);
		}
		SRV = DXUtility.CreateShaderResourceView(device, Buffer, Format.Unknown, ShaderResourceViewDimension.Buffer, 0, 0, StructCount, 0);
		UAV = DXUtility.CreateUnorderedAccessView(device, Buffer, Format.Unknown, UnorderedAccessViewDimension.Buffer, 0, StructCount, UnorderedAccessViewBufferFlags.None, 0);
		UAVs = new UnorderedAccessView[1] { UAV };
	}
}
