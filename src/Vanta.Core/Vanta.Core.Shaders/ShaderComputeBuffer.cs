using Vanta.Core.Rendering.DirectX;
using SharpDX.DXGI;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class ShaderComputeBuffer
{
	public int StructSize;

	public int StructCount;

	public int Size;

	public Buffer Buffer;

	public ShaderResourceView ShaderResourceView;

	public UnorderedAccessView UnorderedAccessView;

	public UnorderedAccessView[] UnorderedAccessViews;

	public ShaderComputeBuffer(int itemSize, int itemCount)
	{
		StructSize = itemSize;
		StructCount = itemCount;
		Size = StructSize * StructCount;
	}

	public void Create(SharpDX.Direct3D11.Device device)
	{
		Buffer = DXUtility.CreateBuffer(device, Size, ResourceUsage.Default, BindFlags.ShaderResource | BindFlags.UnorderedAccess, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, StructSize);
		ShaderResourceView = DXUtility.CreateShaderResourceView(device, Buffer, Format.Unknown, ShaderResourceViewDimension.Buffer, 0, 0, StructCount, 0);
		UnorderedAccessView = DXUtility.CreateUnorderedAccessView(device, Buffer, Format.Unknown, UnorderedAccessViewDimension.Buffer, 0, StructCount, UnorderedAccessViewBufferFlags.None, 0);
		UnorderedAccessViews = new UnorderedAccessView[1] { UnorderedAccessView };
	}

	public void Dispose()
	{
		UnorderedAccessViews = null;
		if (UnorderedAccessView != null)
		{
			UnorderedAccessView.Dispose();
			UnorderedAccessView = null;
		}
		if (ShaderResourceView != null)
		{
			ShaderResourceView.Dispose();
			ShaderResourceView = null;
		}
		if (Buffer != null)
		{
			Buffer.Dispose();
			Buffer = null;
		}
	}
}
