using System;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using SharpDX.DXGI;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class CSMShadowmap : Shadowmap
{
	public CSMShadowView View;

	public static Setting CascadeCount = Settings.Register("Render.CSM.CascadeCount", SettingType.Int, 4, requireRestart: true);

	public static Setting TextureSize = Settings.Register("Render.CSM.TextureSize", SettingType.Int, 1024, requireRestart: true);

	public static Setting PCFSize = Settings.Register("Render.CSM.PCFSize", SettingType.Int, 3);

	public static Setting PCFOffset = Settings.Register("Render.CSM.PCFOffset", SettingType.Float, 0.0005f);

	public static Setting BlurBetweenCascades = Settings.Register("Render.CSM.BlurBetweenCascades", SettingType.Float, 0.05f);

	public static Setting MaxShadowDistance = Settings.Register("Render.CSM.MaxShadowDistance", SettingType.Float, 3000f);

	public static Setting CascadeInterval0 = Settings.Register("Render.CSM.CascadeInterval0", SettingType.Float, 7f);

	public static Setting CascadeInterval1 = Settings.Register("Render.CSM.CascadeInterval1", SettingType.Float, 20f);

	public static Setting CascadeInterval2 = Settings.Register("Render.CSM.CascadeInterval2", SettingType.Float, 65f);

	public static Setting CascadeInterval3 = Settings.Register("Render.CSM.CascadeInterval3", SettingType.Float, 500f);

	public static Setting CascadeInterval4 = Settings.Register("Render.CSM.CascadeInterval4", SettingType.Float, 1000f);

	public static Setting CascadeInterval5 = Settings.Register("Render.CSM.CascadeInterval5", SettingType.Float, 3000f);

	public static Setting CascadeInterval6 = Settings.Register("Render.CSM.CascadeInterval6", SettingType.Float, 5000f);

	public static Setting CascadeInterval7 = Settings.Register("Render.CSM.CascadeInterval7", SettingType.Float, 10000f);

	public static long EstimateVramUsage()
	{
		int num = TextureSize.GetInt();
		int num2 = Math.Min(CascadeCount.GetInt(), 8);
		return num * num * num2 * 4;
	}

	public CSMShadowmap(SharpDX.Direct3D11.Device device, CSMShadowView view)
	{
		View = view;
		int num = TextureSize.GetInt();
		int num2 = Math.Min(CascadeCount.GetInt(), 8);
		DepthTexture = DXUtility.CreateTexture2D(device, num * num2, num, 1, 1, Format.R32_Typeless, 1, 0, ResourceUsage.Default, BindFlags.ShaderResource | BindFlags.DepthStencil, CpuAccessFlags.None, ResourceOptionFlags.None);
		DepthTextureSS = DXUtility.CreateSamplerState(device, TextureAddressMode.Border, new ColourF(0f), Comparison.Less, Filter.ComparisonMinMagLinearMipPoint, 0, 0f, 0f, 0f);
		DepthTextureSRV = DXUtility.CreateShaderResourceView(device, DepthTexture, Format.R32_Float, ShaderResourceViewDimension.Texture2D, 1, 0, 0, 0);
		DepthTextureDSV = DXUtility.CreateDepthStencilView(device, DepthTexture, Format.D32_Float, DepthStencilViewDimension.Texture2D);
		DepthRenderRS = DXUtility.CreateRasterizerState(device, FillMode.Solid, CullMode.None, depthClipEnable: false, scissorEnable: false, multisampleEnable: false, 0, 0f, 1f);
		DepthRenderDS = DXUtility.CreateDepthStencilState(device, depthEnable: true, DepthWriteMask.All);
		GraphicsMemoryUsage = num * num * num2 * 4;
	}

	public override void Clear(DeviceContext context)
	{
		context.ClearDepthStencilView(DepthTextureDSV, DepthStencilClearFlags.Depth, 1f, 0);
	}

	public override void BeginDepthRender(DeviceContext context, int cascadeIndex)
	{
		context.OutputMerger.SetRenderTargets(DepthTextureDSV, (RenderTargetView)null);
		context.Rasterizer.SetViewport(View.Cascades[cascadeIndex].DepthRenderVP);
	}

	public override void UpdateRenderVars(ShaderVarBuffer vars)
	{
		if (vars is CSMShaderShadowmapVars)
		{
			BufferUtil.WriteStruct(vars.Data, 0, ref View.RenderVars);
			vars.IsDirty = true;
		}
	}
}
