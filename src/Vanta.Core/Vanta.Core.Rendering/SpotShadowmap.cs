using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.Shaders;
using SharpDX.DXGI;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class SpotShadowmap : Shadowmap
{
	public SpotShadowView View;

	public uint SampleCount;

	public float SampleOffset;

	public int Size;

	public float SizeInv;

	public float Bias;

	public static Setting TextureSize = Settings.Register("Render.SpotShadowmap.TextureSize", SettingType.Int, 2048, requireRestart: true);

	public static long EstimateVramUsage()
	{
		int num = TextureSize.GetInt();
		return num * num * 4;
	}

	public SpotShadowmap(SharpDX.Direct3D11.Device device, SpotShadowView view)
	{
		View = view;
		Size = TextureSize.GetInt();
		SizeInv = 1f / (float)Size;
		SampleOffset = SizeInv * 1.5f;
		SampleCount = 1u;
		Bias = 0.0002f;
		DepthTexture = DXUtility.CreateTexture2D(device, Size, Size, 1, 1, Format.R32_Typeless, 1, 0, ResourceUsage.Default, BindFlags.ShaderResource | BindFlags.DepthStencil, CpuAccessFlags.None, ResourceOptionFlags.None);
		DepthTextureSS = DXUtility.CreateSamplerState(device, TextureAddressMode.Border, new ColourF(0f), Comparison.Less, Filter.ComparisonMinMagLinearMipPoint, 0, 0f, 0f, 0f);
		DepthTextureSRV = DXUtility.CreateShaderResourceView(device, DepthTexture, Format.R32_Float, ShaderResourceViewDimension.Texture2D, 1, 0, 0, 0);
		DepthTextureDSV = DXUtility.CreateDepthStencilView(device, DepthTexture, Format.D32_Float, DepthStencilViewDimension.Texture2D);
		DepthRenderRS = DXUtility.CreateRasterizerState(device, FillMode.Solid, CullMode.Front, depthClipEnable: false, scissorEnable: false, multisampleEnable: false, 0, 0f, 1f);
		DepthRenderDS = DXUtility.CreateDepthStencilState(device, depthEnable: true, DepthWriteMask.All);
		GraphicsMemoryUsage = Size * Size * 4;
	}

	public override void Clear(DeviceContext context)
	{
		context.ClearDepthStencilView(DepthTextureDSV, DepthStencilClearFlags.Depth, 1f, 0);
	}

	public override void BeginDepthRender(DeviceContext context, int cascadeIndex)
	{
		context.OutputMerger.SetRenderTargets(DepthTextureDSV, (RenderTargetView)null);
		context.Rasterizer.SetViewport(View.DepthRenderVP);
	}

	public override void UpdateRenderVars(ShaderVarBuffer vars)
	{
	}
}
