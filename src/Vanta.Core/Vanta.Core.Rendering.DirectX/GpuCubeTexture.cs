using Vanta.Core.Numerics;
using SharpDX.DXGI;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering.DirectX;

public class GpuCubeTexture
{
	public Texture2D Texture;

	public RenderTargetView[] RTVs;

	public RenderTargetView[][] MipRTVs;

	public ShaderResourceView SRV;

	public long VramUsage;

	public static long EstimateVramUsage(int s, Format f, int mips = 1)
	{
		long num = DXUtility.ElementSize(f);
		return s * s * num * 6 * ((mips <= 1) ? 1 : 2);
	}

	public void Init(SharpDX.Direct3D11.Device device, int s, Format f, int mips = 1)
	{
		VramUsage = 0L;
		ResourceUsage usage = ResourceUsage.Default;
		BindFlags bindFlags = BindFlags.ShaderResource | BindFlags.RenderTarget;
		long num = DXUtility.ElementSize(f);
		RenderTargetViewDimension viewDimension = RenderTargetViewDimension.Texture2DArray;
		ShaderResourceViewDimension viewDimension2 = ShaderResourceViewDimension.TextureCube;
		Texture = DXUtility.CreateTexture2D(device, s, s, mips, 6, f, 1, 0, usage, bindFlags, CpuAccessFlags.None, ResourceOptionFlags.TextureCube);
		SRV = DXUtility.CreateShaderResourceView(device, Texture, f, viewDimension2, mips, 0, 0, 0);
		RTVs = new RenderTargetView[6];
		for (int i = 0; i < 6; i++)
		{
			RTVs[i] = DXUtility.CreateRenderTargetView(device, Texture, f, viewDimension, 0, 1, i);
		}
		if (mips > 1)
		{
			MipRTVs = new RenderTargetView[mips][];
			MipRTVs[0] = RTVs;
			for (int j = 1; j < mips; j++)
			{
				MipRTVs[j] = new RenderTargetView[6];
				for (int k = 0; k < 6; k++)
				{
					MipRTVs[j][k] = DXUtility.CreateRenderTargetView(device, Texture, f, viewDimension, j, 1, k);
				}
			}
		}
		VramUsage = s * s * num * 6 * ((mips <= 1) ? 1 : 2);
	}

	public void Dispose()
	{
		if (RTVs != null)
		{
			for (int i = 0; i < 6; i++)
			{
				RTVs[i].Dispose();
			}
			RTVs = null;
		}
		if (MipRTVs != null)
		{
			for (int j = 0; j < MipRTVs.Length; j++)
			{
				for (int k = 0; k < 6; k++)
				{
					MipRTVs[j][k].Dispose();
				}
			}
			MipRTVs = null;
		}
		if (SRV != null)
		{
			SRV.Dispose();
			SRV = null;
		}
		if (Texture != null)
		{
			Texture.Dispose();
			Texture = null;
		}
		VramUsage = 0L;
	}

	public GpuCubeTexture(SharpDX.Direct3D11.Device device, int s, Format f, int mips = 1)
	{
		Init(device, s, f, mips);
	}

	public void Clear(DeviceContext context, int i, ColourF colour)
	{
		context.ClearRenderTargetView(RTVs[i], colour);
	}

	public void Clear(DeviceContext context, ColourF colour)
	{
		for (int i = 0; i < 6; i++)
		{
			Clear(context, i, colour);
		}
	}

	public void SetRenderTarget(DeviceContext context, int i)
	{
		context.OutputMerger.SetRenderTargets(null, RTVs[i]);
	}

	public void SetRenderTarget(DeviceContext context, int i, int mip)
	{
		context.OutputMerger.SetRenderTargets(null, MipRTVs[mip][i]);
	}
}
