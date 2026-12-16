using System;
using System.Runtime.InteropServices;
using SharpDX;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering.DirectX;

public class GpuABuffer<T> : GpuBuffer where T : struct
{
	public GpuABuffer(Device device, int count)
	{
		StructCount = count;
		StructSize = Marshal.SizeOf<T>();
		BufferSize = StructCount * StructSize;
		Buffer = new SharpDX.Direct3D11.Buffer(device, BufferSize, ResourceUsage.Dynamic, BindFlags.ConstantBuffer, CpuAccessFlags.Write, ResourceOptionFlags.None, 0);
	}

	public void Update(DeviceContext context, T[] data)
	{
		SharpDX.Utilities.Write(context.MapSubresource(Buffer, 0, MapMode.WriteDiscard, MapFlags.None).DataPointer, data, 0, Math.Min(data.Length, StructCount));
		context.UnmapSubresource(Buffer, 0);
	}
}
