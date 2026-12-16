using System.Runtime.InteropServices;
using SharpDX;
using SharpDX.DXGI;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering.DirectX;

public class GpuCBuffer<T> : GpuBuffer where T : struct
{
	public int Count;

	public T[] DataArray;

	public GpuCBuffer(SharpDX.Direct3D11.Device device, int count)
	{
		StructCount = count;
		StructSize = Marshal.SizeOf<T>();
		BufferSize = StructCount * StructSize;
		Buffer = new Buffer(device, BufferSize, ResourceUsage.Dynamic, BindFlags.ShaderResource, CpuAccessFlags.Write, ResourceOptionFlags.BufferStructured, StructSize);
		SRV = DXUtility.CreateShaderResourceView(device, Buffer, Format.Unknown, ShaderResourceViewDimension.Buffer, 0, 0, StructCount, 0);
		Count = 0;
		DataArray = new T[count];
	}

	public GpuCBuffer(SharpDX.Direct3D11.Device device, int structSize, int structCount)
	{
		StructCount = structCount;
		StructSize = structSize;
		BufferSize = StructCount * StructSize;
		Buffer = new Buffer(device, BufferSize, ResourceUsage.Dynamic, BindFlags.ShaderResource, CpuAccessFlags.Write, ResourceOptionFlags.BufferStructured, StructSize);
		SRV = DXUtility.CreateShaderResourceView(device, Buffer, Format.Unknown, ShaderResourceViewDimension.Buffer, 0, 0, StructCount, 0);
	}

	public void Clear()
	{
		Count = 0;
	}

	public bool Add(in T item)
	{
		if (Count < StructCount)
		{
			DataArray[Count] = item;
			Count++;
			return true;
		}
		return false;
	}

	public void Update(DeviceContext context)
	{
		SharpDX.Utilities.Write(context.MapSubresource(Buffer, 0, MapMode.WriteDiscard, SharpDX.Direct3D11.MapFlags.None).DataPointer, DataArray, 0, Count);
		context.UnmapSubresource(Buffer, 0);
	}

	public void Update(DeviceContext context, T[] data)
	{
		SharpDX.Utilities.Write(context.MapSubresource(Buffer, 0, MapMode.WriteDiscard, SharpDX.Direct3D11.MapFlags.None).DataPointer, data, 0, data.Length);
		context.UnmapSubresource(Buffer, 0);
	}
}
