using SharpDX;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering.DirectX;

public abstract class GpuBuffer
{
	public int StructSize;

	public int StructCount;

	public int BufferSize;

	public Buffer Buffer;

	public ShaderResourceView SRV;

	public UnorderedAccessView UAV;

	public UnorderedAccessView[] UAVs;

	public static UnorderedAccessView[] UAVNull = new UnorderedAccessView[1];

	public static int[] UAVInitialCounts = new int[1] { -1 };

	public void Dispose()
	{
		UAVs = null;
		if (UAV != null)
		{
			UAV.Dispose();
			UAV = null;
		}
		if (SRV != null)
		{
			SRV.Dispose();
			SRV = null;
		}
		if (Buffer != null)
		{
			Buffer.Dispose();
			Buffer = null;
		}
	}

	public void Update(DeviceContext context, byte[] data, int structCount)
	{
		if (structCount != 0)
		{
			int count = structCount * StructSize;
			SharpDX.Utilities.Write(context.MapSubresource(Buffer, 0, MapMode.WriteDiscard, MapFlags.None).DataPointer, data, 0, count);
			context.UnmapSubresource(Buffer, 0);
		}
	}

	public void SetVSCBuffer(DeviceContext context, int slot)
	{
		context.VertexShader.SetConstantBuffer(slot, Buffer);
	}

	public void SetPSCBuffer(DeviceContext context, int slot)
	{
		context.PixelShader.SetConstantBuffer(slot, Buffer);
	}

	public void SetVSResource(DeviceContext context, int slot)
	{
		context.VertexShader.SetShaderResource(slot, SRV);
	}

	public void SetPSResource(DeviceContext context, int slot)
	{
		context.PixelShader.SetShaderResource(slot, SRV);
	}
}
