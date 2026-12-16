using System.Runtime.InteropServices;
using SharpDX;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering.DirectX;

public class GpuVBuffer<T> : GpuBuffer where T : struct
{
	public T Vars;

	public bool Flag;

	public GpuVBuffer(Device device)
	{
		BufferSize = Marshal.SizeOf<T>();
		Buffer = new Buffer(device, BufferSize, ResourceUsage.Dynamic, BindFlags.ConstantBuffer, CpuAccessFlags.Write, ResourceOptionFlags.None, 0);
	}

	public void Update(DeviceContext context)
	{
		try
		{
			SharpDX.Utilities.Write(context.MapSubresource(Buffer, 0, MapMode.WriteDiscard, MapFlags.None).DataPointer, ref Vars);
			context.UnmapSubresource(Buffer, 0);
		}
		catch
		{
		}
	}
}
