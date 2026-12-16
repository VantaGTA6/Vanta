using System;
using Vanta.Core.Numerics;
using SharpDX.DXGI;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering.DirectX;

public class GpuTexture
{
	public Texture2D Texture;

	public Texture2D TextureMS;

	public Texture2D Depth;

	public Texture2D DepthMS;

	public RenderTargetView RTV;

	public DepthStencilView DSV;

	public RenderTargetView MSRTV;

	public DepthStencilView MSDSV;

	public RenderTargetView[] MipRTVs;

	public ShaderResourceView[] MipSRVs;

	public ShaderResourceView MSSRV;

	public ShaderResourceView SRV;

	public ShaderResourceView DepthSRV;

	public Format Format;

	public int VramUsage;

	public int Width;

	public int Height;

	public int Mips;

	public bool Multisampled;

	public bool UseDepth;

	public void Init(SharpDX.Direct3D11.Device device, int w, int h, Format f, int sc, int sq, bool depth, Format df, bool msonly, int mips, bool genmips)
	{
		Format = f;
		VramUsage = 0;
		Width = w;
		Height = h;
		Mips = mips;
		Multisampled = sc > 1;
		UseDepth = depth;
		ResourceUsage usage = ResourceUsage.Default;
		BindFlags bindFlags = BindFlags.ShaderResource | BindFlags.RenderTarget;
		ResourceOptionFlags miscFlags = (genmips ? ResourceOptionFlags.GenerateMipMaps : ResourceOptionFlags.None);
		RenderTargetViewDimension viewDimension = RenderTargetViewDimension.Texture2D;
		ShaderResourceViewDimension viewDimension2 = ShaderResourceViewDimension.Texture2D;
		int num = DXUtility.ElementSize(f);
		int num2 = w * h;
		BindFlags bindFlags2 = BindFlags.ShaderResource | BindFlags.DepthStencil;
		DepthStencilViewDimension viewDimension3 = DepthStencilViewDimension.Texture2D;
		Format depthTexFormat = GetDepthTexFormat(df);
		Format depthSrvFormat = GetDepthSrvFormat(df);
		if (!msonly)
		{
			Texture = DXUtility.CreateTexture2D(device, w, h, mips, 1, f, 1, 0, usage, bindFlags, CpuAccessFlags.None, miscFlags);
			RTV = DXUtility.CreateRenderTargetView(device, Texture, f, viewDimension, 0, 0, 0);
			SRV = DXUtility.CreateShaderResourceView(device, Texture, f, viewDimension2, mips, 0, 0, 0);
			VramUsage += num2 * num;
			if (mips > 1)
			{
				VramUsage += num2 * num / 2;
				MipRTVs = new RenderTargetView[mips];
				MipRTVs[0] = RTV;
				for (int i = 1; i < mips; i++)
				{
					MipRTVs[i] = DXUtility.CreateRenderTargetView(device, Texture, f, viewDimension, i, 0, 0);
				}
				MipSRVs = new ShaderResourceView[mips];
				for (int j = 0; j < mips; j++)
				{
					MipSRVs[j] = DXUtility.CreateShaderResourceView(device, Texture, f, viewDimension2, 1, j, 0, 0);
				}
			}
		}
		if (Multisampled)
		{
			viewDimension = RenderTargetViewDimension.Texture2DMultisampled;
			viewDimension3 = DepthStencilViewDimension.Texture2DMultisampled;
			viewDimension2 = ShaderResourceViewDimension.Texture2DMultisampled;
			TextureMS = DXUtility.CreateTexture2D(device, w, h, 1, 1, f, sc, sq, usage, bindFlags, CpuAccessFlags.None, ResourceOptionFlags.None);
			MSRTV = DXUtility.CreateRenderTargetView(device, TextureMS, f, viewDimension, 0, 0, 0);
			MSSRV = DXUtility.CreateShaderResourceView(device, TextureMS, f, viewDimension2, 1, 0, 0, 0);
			VramUsage += num2 * num * sc;
			if (depth)
			{
				DepthMS = DXUtility.CreateTexture2D(device, w, h, 1, 1, depthTexFormat, sc, sq, usage, bindFlags2, CpuAccessFlags.None, ResourceOptionFlags.None);
				MSDSV = DXUtility.CreateDepthStencilView(device, DepthMS, df, viewDimension3);
				DepthSRV = DXUtility.CreateShaderResourceView(device, DepthMS, depthSrvFormat, viewDimension2, 1, 0, 0, 0);
				VramUsage += num2 * DXUtility.ElementSize(df) * sc;
			}
		}
		else if (!msonly && depth)
		{
			Depth = DXUtility.CreateTexture2D(device, w, h, 1, 1, depthTexFormat, sc, sq, usage, bindFlags2, CpuAccessFlags.None, ResourceOptionFlags.None);
			DSV = DXUtility.CreateDepthStencilView(device, Depth, df, viewDimension3);
			DepthSRV = DXUtility.CreateShaderResourceView(device, Depth, depthSrvFormat, viewDimension2, 1, 0, 0, 0);
			VramUsage += num2 * DXUtility.ElementSize(df);
		}
	}

	public void Dispose()
	{
		if (SRV != null)
		{
			SRV.Dispose();
			SRV = null;
		}
		if (DepthSRV != null)
		{
			DepthSRV.Dispose();
			DepthSRV = null;
		}
		if (MSDSV != null)
		{
			MSDSV.Dispose();
			MSDSV = null;
		}
		if (MSRTV != null)
		{
			MSRTV.Dispose();
			MSRTV = null;
		}
		if (MSSRV != null)
		{
			MSSRV.Dispose();
			MSSRV = null;
		}
		if (DSV != null)
		{
			DSV.Dispose();
			DSV = null;
		}
		if (RTV != null)
		{
			RTV.Dispose();
			RTV = null;
		}
		if (MipRTVs != null)
		{
			for (int i = 0; i < MipRTVs.Length; i++)
			{
				MipRTVs[i]?.Dispose();
			}
			MipRTVs = null;
		}
		if (MipSRVs != null)
		{
			for (int j = 0; j < MipSRVs.Length; j++)
			{
				MipSRVs[j]?.Dispose();
			}
			MipSRVs = null;
		}
		if (DepthMS != null)
		{
			DepthMS.Dispose();
			DepthMS = null;
		}
		if (Depth != null)
		{
			Depth.Dispose();
			Depth = null;
		}
		if (TextureMS != null)
		{
			TextureMS.Dispose();
			TextureMS = null;
		}
		if (Texture != null)
		{
			Texture.Dispose();
			Texture = null;
		}
		VramUsage = 0;
	}

	public GpuTexture(SharpDX.Direct3D11.Device device, int w, int h, Format f, int sc, int sq, bool depth, Format df, bool msonly = false, int mips = 1, bool genmips = false)
	{
		Init(device, w, h, f, sc, sq, depth, df, msonly, mips, genmips);
	}

	public GpuTexture(SharpDX.Direct3D11.Device device, int w, int h, Format f, int sc, int sq)
	{
		Init(device, w, h, f, sc, sq, depth: false, Format.Unknown, msonly: false, 1, genmips: false);
	}

	public GpuTexture(SharpDX.Direct3D11.Device device, int w, int h, Format f)
	{
		Init(device, w, h, f, 1, 0, depth: false, Format.Unknown, msonly: false, 1, genmips: false);
	}

	public void Clear(DeviceContext context, ColourF colour)
	{
		if (Multisampled)
		{
			context.ClearRenderTargetView(MSRTV, colour);
			if (UseDepth)
			{
				context.ClearDepthStencilView(MSDSV, DepthStencilClearFlags.Depth, 0f, 0);
			}
		}
		else
		{
			context.ClearRenderTargetView(RTV, colour);
			if (UseDepth)
			{
				context.ClearDepthStencilView(DSV, DepthStencilClearFlags.Depth, 0f, 0);
			}
		}
	}

	public void ClearDepth(DeviceContext context)
	{
		if (UseDepth)
		{
			if (Multisampled)
			{
				context.ClearDepthStencilView(MSDSV, DepthStencilClearFlags.Depth, 0f, 0);
			}
			else
			{
				context.ClearDepthStencilView(DSV, DepthStencilClearFlags.Depth, 0f, 0);
			}
		}
	}

	public void SetRenderTarget(DeviceContext context)
	{
		if (Multisampled)
		{
			context.OutputMerger.SetRenderTargets(UseDepth ? MSDSV : null, MSRTV);
		}
		else
		{
			context.OutputMerger.SetRenderTargets(UseDepth ? DSV : null, RTV);
		}
	}

	public void SetMipRenderTarget(DeviceContext context, int mip)
	{
		if (mip == 0 && RTV != null)
		{
			// Single-level textures do not allocate the per-mip view arrays.
			context.OutputMerger.SetRenderTargets(RTV);
		}
		else if (mip > 0 && MipRTVs != null && MipRTVs.Length > mip)
		{
			context.OutputMerger.SetRenderTargets(MipRTVs[mip]);
		}
	}

	public void ResolveMS(DeviceContext context)
	{
		int num = 0;
		context.ResolveSubresource(TextureMS, num, Texture, num, Format);
	}

	public static Format GetDepthTexFormat(Format df)
	{
		Format result = Format.R32_Typeless;
		switch (df)
		{
		case Format.D16_UNorm:
			result = Format.R16_Typeless;
			break;
		case Format.D24_UNorm_S8_UInt:
			result = Format.R24G8_Typeless;
			break;
		case Format.D32_Float:
			result = Format.R32_Typeless;
			break;
		case Format.D32_Float_S8X24_UInt:
			result = Format.R32G8X24_Typeless;
			break;
		}
		return result;
	}

	public static Format GetDepthSrvFormat(Format df)
	{
		Format result = Format.R32_Float;
		switch (df)
		{
		case Format.D16_UNorm:
			result = Format.R16_UNorm;
			break;
		case Format.D24_UNorm_S8_UInt:
			result = Format.R24_UNorm_X8_Typeless;
			break;
		case Format.D32_Float:
			result = Format.R32_Float;
			break;
		case Format.D32_Float_S8X24_UInt:
			result = Format.R32_Float_X8X24_Typeless;
			break;
		}
		return result;
	}

	public static long EstimateVramUsage(int w, int h, Format f, int sc = 1, bool depth = false, Format df = Format.Unknown, bool msonly = false, int mips = 1)
	{
		int num = DXUtility.ElementSize(f);
		int num2 = w * h;
		long num3 = 0L;
		if (!msonly)
		{
			num3 += num2 * num;
			if (mips > 1)
			{
				num3 += num2 * num / 2;
			}
		}
		if (sc > 1)
		{
			num3 += num2 * num * sc;
			if (depth)
			{
				num3 += num2 * DXUtility.ElementSize(df) * sc;
			}
		}
		else if (!msonly && depth)
		{
			num3 += num2 * DXUtility.ElementSize(df);
		}
		return num3;
	}

	public static int GetMipChainSize(int w, int h, int minSize = 1)
	{
		int num = Math.Min(w, h);
		int num2 = 1;
		while (num > minSize)
		{
			num2++;
			num /= 2;
		}
		return num2;
	}
}
