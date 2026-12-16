using Vanta.Core.Numerics;
using SharpDX.DXGI;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering.DirectX;

public class GpuMultiTexture
{
	public Texture2D[] Textures;

	public Texture2D Depth;

	public RenderTargetView[] RTVs;

	public DepthStencilView DSV;

	public ShaderResourceView[] SRVs;

	public ShaderResourceView DepthSRV;

	public long VramUsage;

	public bool UseDepth;

	public int Count;

	public bool Multisampled;

	public int MultisampleCount;

	public static long EstimateVramUsage(int w, int h, Format[] formats, bool depth, Format df, int multisamplecount)
	{
		long num = 0L;
		int num2 = w * h;
		for (int i = 0; i < formats.Length; i++)
		{
			int num3 = DXUtility.ElementSize(formats[i]);
			num += num2 * num3 * multisamplecount;
		}
		if (depth)
		{
			num += num2 * DXUtility.ElementSize(df) * multisamplecount;
		}
		return num;
	}

	public void Init(SharpDX.Direct3D11.Device device, int w, int h, Format[] formats, bool depth, Format df, int multisamplecount)
	{
		Count = formats.Length;
		VramUsage = 0L;
		UseDepth = depth;
		MultisampleCount = multisamplecount;
		Multisampled = multisamplecount > 1;
		ResourceUsage usage = ResourceUsage.Default;
		BindFlags bindFlags = BindFlags.ShaderResource | BindFlags.RenderTarget;
		int num = w * h;
		BindFlags bindFlags2 = BindFlags.ShaderResource | BindFlags.DepthStencil;
		RenderTargetViewDimension viewDimension = RenderTargetViewDimension.Texture2D;
		ShaderResourceViewDimension viewDimension2 = ShaderResourceViewDimension.Texture2D;
		DepthStencilViewDimension viewDimension3 = DepthStencilViewDimension.Texture2D;
		if (Multisampled)
		{
			viewDimension = RenderTargetViewDimension.Texture2DMultisampled;
			viewDimension2 = ShaderResourceViewDimension.Texture2DMultisampled;
			viewDimension3 = DepthStencilViewDimension.Texture2DMultisampled;
		}
		Textures = new Texture2D[Count];
		RTVs = new RenderTargetView[Count];
		SRVs = new ShaderResourceView[Count];
		for (int i = 0; i < Count; i++)
		{
			Format format = formats[i];
			int num2 = DXUtility.ElementSize(format);
			Textures[i] = DXUtility.CreateTexture2D(device, w, h, 1, 1, format, multisamplecount, 0, usage, bindFlags, CpuAccessFlags.None, ResourceOptionFlags.None);
			RTVs[i] = DXUtility.CreateRenderTargetView(device, Textures[i], format, viewDimension, 0, 0, 0);
			SRVs[i] = DXUtility.CreateShaderResourceView(device, Textures[i], format, viewDimension2, 1, 0, 0, 0);
			VramUsage += num * num2 * multisamplecount;
		}
		if (depth)
		{
			Format depthTexFormat = GpuTexture.GetDepthTexFormat(df);
			Format depthSrvFormat = GpuTexture.GetDepthSrvFormat(df);
			Depth = DXUtility.CreateTexture2D(device, w, h, 1, 1, depthTexFormat, multisamplecount, 0, usage, bindFlags2, CpuAccessFlags.None, ResourceOptionFlags.None);
			DSV = DXUtility.CreateDepthStencilView(device, Depth, df, viewDimension3);
			DepthSRV = DXUtility.CreateShaderResourceView(device, Depth, depthSrvFormat, viewDimension2, 1, 0, 0, 0);
			VramUsage += num * DXUtility.ElementSize(df) * multisamplecount;
		}
	}

	public void Dispose()
	{
		for (int i = 0; i < Count; i++)
		{
			SRVs[i].Dispose();
			RTVs[i].Dispose();
			Textures[i].Dispose();
		}
		SRVs = null;
		RTVs = null;
		Textures = null;
		if (DSV != null)
		{
			DSV.Dispose();
			DSV = null;
		}
		if (DepthSRV != null)
		{
			DepthSRV.Dispose();
			DepthSRV = null;
		}
		if (Depth != null)
		{
			Depth.Dispose();
			Depth = null;
		}
		VramUsage = 0L;
	}

	public GpuMultiTexture(SharpDX.Direct3D11.Device device, int w, int h, Format[] formats, bool depth, Format df, int msc = 1)
	{
		Init(device, w, h, formats, depth, df, msc);
	}

	public GpuMultiTexture(SharpDX.Direct3D11.Device device, int w, int h, Format[] formats, int msc = 1)
	{
		Init(device, w, h, formats, depth: false, Format.Unknown, msc);
	}

	public void Clear(DeviceContext context, ColourF colour)
	{
		for (int i = 0; i < Count; i++)
		{
			context.ClearRenderTargetView(RTVs[i], colour);
		}
		if (UseDepth)
		{
			context.ClearDepthStencilView(DSV, DepthStencilClearFlags.Depth, 0f, 0);
		}
	}

	public void ClearDepth(DeviceContext context)
	{
		if (UseDepth)
		{
			context.ClearDepthStencilView(DSV, DepthStencilClearFlags.Depth, 0f, 0);
		}
	}

	public void SetRenderTargets(DeviceContext context)
	{
		context.OutputMerger.SetRenderTargets(UseDepth ? DSV : null, RTVs);
	}
}
