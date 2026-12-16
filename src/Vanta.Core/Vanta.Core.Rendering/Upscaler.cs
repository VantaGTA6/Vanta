using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.Shaders;
using SharpDX.DXGI;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class Upscaler
{
	public Renderer Renderer;

	public DXManager DXMan;

	public SharpDX.Direct3D11.Device Device;

	public int WindowWidth;

	public int WindowHeight;

	public int RenderWidth;

	public int RenderHeight;

	public float ScalingFactor = 1f;

	public static Setting AutoSizeSetting = Settings.Register("Render.UpscaleAutoEnable", SettingType.Bool, true);

	public static Setting MaxWidthSetting = Settings.Register("Render.UpscaleAutoMaxWidth", SettingType.Int, 1920);

	public static Setting ScalingFactorSetting = Settings.Register("Render.UpscaleManualFactor", SettingType.Float, 1f);

	public long VramUsage;

	public GpuTexture Primary;

	public Viewport PrimaryViewport;

	private UpscaleShader Shader = CoreShaders.Get<UpscaleShader>();

	public Upscaler(Renderer renderer, int windowWidth, int windowHeight)
	{
		Renderer = renderer;
		DXMan = renderer.DXMan;
		Device = renderer.Device;
		CreateBuffers(windowWidth, windowHeight);
	}

	public void Dispose()
	{
		DisposeBuffers();
	}

	private void CalcRenderSize(int w, int h)
	{
		if (AutoSizeSetting.GetBool())
		{
			int num = MaxWidthSetting.GetInt();
			if (w <= num)
			{
				ScalingFactor = 1f;
			}
			else
			{
				ScalingFactor = (float)w / (float)num;
			}
		}
		else
		{
			ScalingFactor = ScalingFactorSetting.GetFloat();
		}
		WindowWidth = w;
		WindowHeight = h;
		RenderWidth = (int)((float)WindowWidth / ScalingFactor);
		RenderHeight = (int)((float)WindowHeight / ScalingFactor);
	}

	public void CreateBuffers(int windowWidth, int windowHeight)
	{
		DisposeBuffers();
		CalcRenderSize(windowWidth, windowHeight);
		if (ScalingFactor != 1f)
		{
			Format f = Format.R8G8B8A8_UNorm;
			Primary = new GpuTexture(Device, RenderWidth, RenderHeight, f);
			PrimaryViewport = new Viewport(0f, 0f, RenderWidth, RenderHeight, 0f, 1f);
			VramUsage += Primary.VramUsage;
		}
	}

	public void DisposeBuffers()
	{
		if (Primary != null)
		{
			Primary.Dispose();
			Primary = null;
		}
		VramUsage = 0L;
	}

	public void SetPrimaryRenderTarget(DeviceContext context)
	{
		if (ScalingFactor == 1f)
		{
			DXMan.SetDefaultRenderTarget(context);
			return;
		}
		Primary.SetRenderTarget(context);
		context.Rasterizer.SetViewport(PrimaryViewport);
	}

	public void Process(DeviceContext context)
	{
		if (ScalingFactor == 1f)
		{
			return;
		}
		DXMan.SetDefaultRenderTarget(context);
		if (Primary != null)
		{
			RenderableShader renderableShader = Renderer.RenderableCache.GetRenderableShader(Shader);
			if (renderableShader != null && renderableShader.IsLoaded && renderableShader.Shader is UpscaleShader upscaleShader)
			{
				RenderStates renderStates = Renderer.RenderStates;
				RenderableMesh fullscreenQuad = Renderer.RenderShapes.FullscreenQuad;
				context.OutputMerger.SetBlendState(renderStates.BSDisabled, null, uint.MaxValue);
				context.OutputMerger.SetDepthStencilState(renderStates.DSDisableAll);
				context.VertexShader.Set(upscaleShader.UpscaleVS.Shader);
				context.PixelShader.Set(upscaleShader.UpscalePS.Shader);
				context.PixelShader.SetShaderResource(0, Primary.SRV);
				context.PixelShader.SetSampler(0, renderStates.SSClampLinear);
				context.InputAssembler.InputLayout = upscaleShader.UpscaleVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
				fullscreenQuad.Render(context);
				context.VertexShader.Set(null);
				context.PixelShader.Set(null);
				context.PixelShader.SetShaderResource(0, null);
				context.PixelShader.SetSampler(0, null);
			}
		}
	}
}
