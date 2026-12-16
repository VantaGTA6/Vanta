using System.Runtime.InteropServices;
using SharpDX.DXGI;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering.DirectX;

public class GpuSBuffer<T> : GpuBuffer where T : struct
{
	public GpuSBuffer(SharpDX.Direct3D11.Device device, T[] data)
	{
		StructCount = data.Length;
		StructSize = Marshal.SizeOf<T>();
		BufferSize = StructCount * StructSize;
		Buffer = Buffer.Create(device, BindFlags.ShaderResource, data, BufferSize, ResourceUsage.Default, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, StructSize);
		SRV = DXUtility.CreateShaderResourceView(device, Buffer, Format.Unknown, ShaderResourceViewDimension.Buffer, 0, 0, StructCount, 0);
	}

	public GpuSBuffer(SharpDX.Direct3D11.Device device, T[] data, int structSize, int structCount)
	{
		StructCount = structCount;
		StructSize = structSize;
		BufferSize = StructCount * StructSize;
		Buffer = Buffer.Create(device, BindFlags.ShaderResource, data, BufferSize, ResourceUsage.Default, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, StructSize);
		SRV = DXUtility.CreateShaderResourceView(device, Buffer, Format.Unknown, ShaderResourceViewDimension.Buffer, 0, 0, StructCount, 0);
	}
}
