using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.Shaders;
using SharpDX.DXGI;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class HDRScene
{
	public static Setting LumBlendSpeed = Settings.Register("Render.HDR.LumBlendSpeed", SettingType.Float, 2f);

	public static Setting EnableBloom = Settings.Register("Render.HDR.EnableBloom", SettingType.Bool, true);

	/// <summary>Lowest mean scene luminance the auto exposure adapts to. Without a floor the exposure brightens a
	/// moonlit night until it looks like day; a floor keeps dark scenes dark while daylight scenes stay above it.</summary>
	public static Setting MinLuminanceSetting = Settings.Register("Render.HDR.MinLuminance", SettingType.Float, 0.01f,
		"Lowest mean luminance the auto exposure adapts to (higher = darker nights)");

	public static Setting EnableFlares = Settings.Register("Render.HDR.EnableFlares", SettingType.Bool, true);

	public static readonly string[] TonemapModeOptions = new string[9] { "Reinhard Extended", "Reinhard", "Reinhard-Jodie", "ACES", "ACES Fitted", "Uncharted 2", "AgX", "Lottes", "Linear" };

	public static Setting TonemapModeSetting = Settings.Register("Render.HDR.TonemapMode", SettingType.String, TonemapModeOptions[0], "Tonemap operator used in the HDR final pass", requireRestart: false, debugOnly: false, TonemapModeOptions);

	private static bool FullPixelReduction = false;

	// Diagnostic process only. The raw reduction sum 1640.25 corresponds
	// to mean luminance .25 at the current fixed 81x81 reduction grid.
	// Keep the real final shader, but eliminate temporal exposure feedback.
	private static readonly bool FixedDiagnosticExposure =
		Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_FIXED_EXPOSURE") == "1"
		&& Array.Exists(Environment.GetCommandLineArgs(), a => a == "--diagnostics" || a == "--material-diagnostics");

	public GpuTexture Primary;

	private GpuDBuffer<float> Reduction0;

	private GpuDBuffer<float> Reduction1;

	private GpuDBuffer<float> LumBlendResult;

	private GpuDBuffer<Vector4> Bloom0;

	private GpuDBuffer<Vector4> Bloom1;

	private GpuTexture Bloom;

	private Renderer Renderer;

	private SharpDX.Direct3D11.Device Device;

	private int Width;

	private int Height;

	public int SampleCount;

	public int SampleQuality;

	private bool Multisampled;

	public long VramUsage;

	private Viewport Viewport;

	private float ElapsedTime;

	private DeferredScene DeferredScene;

	private bool UsePrimary = true;

	private bool ToneMappingEnable = true;

	public float StartupLuminance = 7000f;

	public float MinLuminance = 0.01f;

	public float MaxLuminance = 1000f;

	public float BloomAmount = 0.2f;

	public float BrightThreshold = 0.8f;

	public float FlareThreshold = 5f;

	public float FlareAmount = 0.25f;

	public uint FlareCount = 7u;

	public ColourF[] FlareColours;

	public Vector4[] FlareParams;

	private HDRShader HDRShader = CoreShaders.Get<HDRShader>();

	private ShaderResourceView SceneColourSRV
	{
		get
		{
			ShaderResourceView shaderResourceView = DeferredScene?.SceneColour?.SRV;
			if (UsePrimary || shaderResourceView == null)
			{
				shaderResourceView = Primary.SRV;
			}
			return shaderResourceView;
		}
	}

	// Match the allocation to the actual first-pass dispatch. The default
	// grid always has 11 x 11 groups, even for a small viewport.
	private static (uint X, uint Y) GetReductionDispatch(int width, int height)
	{
		if (!FullPixelReduction)
			return (11u, 11u);
		return ((uint)Math.Ceiling(width / 16.0), (uint)Math.Ceiling(height / 16.0));
	}

	private static int GetReductionCapacity(int width, int height)
	{
		var (x, y) = GetReductionDispatch(width, height);
		return checked((int)(x * y));
	}

	public static long EstimateVramUsage(int width, int height, int sampleCount = -1, bool toneMappingEnable = true)
	{
		if (sampleCount < 0)
		{
			sampleCount = Renderer.MultiSampleCount.GetInt();
		}
		Format f = Format.R32G32B32A32_Float;
		Format df = Format.D32_Float;
		long num = GpuTexture.EstimateVramUsage(width, height, f, sampleCount, depth: true, df);
		if (toneMappingEnable)
		{
			int num2 = GetReductionCapacity(width, height);
			num += 4 * num2 * 2;
			num += 4;
			int num3 = width / 8;
			int num4 = height / 8;
			num2 = num3 * num4;
			f = Format.R16G16B16A16_Float;
			num += 16 * num2 * 2;
			num += GpuTexture.EstimateVramUsage(num3, num4, f, 1, depth: false, df);
		}
		return num;
	}

	public HDRScene(SharpDX.Direct3D11.Device device, int width, int height, int sampleCount = -1, int sampleQuality = -1, bool toneMappingEnable = true)
	{
		if (sampleCount < 0)
		{
			sampleCount = Renderer.MultiSampleCount.GetInt();
		}
		if (sampleQuality < 0)
		{
			sampleQuality = Renderer.MultiSampleQuality.GetInt();
		}
		Device = device;
		Width = width;
		Height = height;
		SampleCount = sampleCount;
		SampleQuality = sampleQuality;
		ToneMappingEnable = toneMappingEnable;
		CreateBuffers(Width, Height);
		FlareColours = new ColourF[8]
		{
			ColourF.FromHSB(0f, 0.9f, 1f),
			ColourF.FromHSB(40f, 0.85f, 1f),
			ColourF.FromHSB(100f, 0.8f, 1f),
			ColourF.FromHSB(200f, 0.75f, 1f),
			ColourF.FromHSB(220f, 0.5f, 1f),
			ColourF.FromHSB(160f, 0.4f, 1f),
			ColourF.FromHSB(70f, 0.3f, 1f),
			ColourF.FromHSB(0f, 0.2f, 1f)
		};
		FlareParams = new Vector4[8]
		{
			new Vector4(-0.3f, 0f, 0f, 0f),
			new Vector4(-0.6f, 0f, 0f, 0f),
			new Vector4(-1.5f, 0f, 0f, 0f),
			new Vector4(-3.5f, 0f, 0f, 0f),
			new Vector4(5.5f, 0f, 0f, 0f),
			new Vector4(2.6f, 0f, 0f, 0f),
			new Vector4(1.5f, 0f, 0f, 0f),
			new Vector4(1.2f, 0f, 0f, 0f)
		};
	}

	public void Dispose()
	{
		DisposeBuffers();
	}

	public void CreateBuffers(int width, int height)
	{
		DisposeBuffers(resizing: true);
		Multisampled = SampleCount > 1;
		Width = width;
		Height = height;
		Viewport = new Viewport(0f, 0f, width, height, 0f, 1f);
		Format f = Format.R32G32B32A32_Float;
		Format df = Format.D32_Float;
		Primary = new GpuTexture(Device, Width, Height, f, SampleCount, SampleQuality, depth: true, df);
		VramUsage += Primary.VramUsage;
		if (ToneMappingEnable)
		{
			int num = GetReductionCapacity(Width, Height);
			Reduction0 = new GpuDBuffer<float>(Device, num);
			Reduction1 = new GpuDBuffer<float>(Device, num);
			VramUsage += 4 * num * 2;
			if (LumBlendResult == null)
			{
				LumBlendResult = new GpuDBuffer<float>(Device, 1, new float[1] { FixedDiagnosticExposure ? 1640.25f : StartupLuminance });
			}
			VramUsage += 4L;
			int num2 = Width / 8;
			int num3 = Height / 8;
			num = num2 * num3;
			f = Format.R16G16B16A16_Float;
			Bloom0 = new GpuDBuffer<Vector4>(Device, num);
			Bloom1 = new GpuDBuffer<Vector4>(Device, num);
			VramUsage += 16 * num * 2;
			Bloom = new GpuTexture(Device, num2, num3, f, 1, 0, depth: false, df);
			VramUsage += Bloom.VramUsage;
		}
	}

	public void DisposeBuffers(bool resizing = false)
	{
		if (Bloom != null)
		{
			Bloom.Dispose();
			Bloom = null;
		}
		if (Bloom0 != null)
		{
			Bloom0.Dispose();
			Bloom0 = null;
		}
		if (Bloom1 != null)
		{
			Bloom1.Dispose();
			Bloom1 = null;
		}
		if (!resizing && LumBlendResult != null)
		{
			LumBlendResult.Dispose();
			LumBlendResult = null;
		}
		if (Reduction0 != null)
		{
			Reduction0.Dispose();
			Reduction0 = null;
		}
		if (Reduction1 != null)
		{
			Reduction1.Dispose();
			Reduction1 = null;
		}
		if (Primary != null)
		{
			Primary.Dispose();
			Primary = null;
		}
		VramUsage = 0L;
	}

	public void Clear(DeviceContext context)
	{
		ColourF colour = new ColourF(0f, 0f, 0f, 0f);
		Primary.Clear(context, colour);
	}

	public void ClearDepth(DeviceContext context)
	{
		Primary.ClearDepth(context);
	}

	public void SetPrimary(DeviceContext context)
	{
		Primary.SetRenderTarget(context);
		context.Rasterizer.SetViewport(Viewport);
	}

	public HDRShader EnsureShader(Renderer renderer)
	{
		RenderableShader renderableShader = renderer.RenderableCache.GetRenderableShader(HDRShader);
		if (renderableShader == null || !renderableShader.IsLoaded)
		{
			return null;
		}
		return renderableShader.Shader as HDRShader;
	}

	public void ResolvePrimaryMS(DeviceContext context, DeferredScene defScene)
	{
		UsePrimary = (defScene?.SSAASampleCount ?? 2) > 1 || defScene?.SceneColour == null;
		if (Multisampled && UsePrimary)
		{
			Primary.ResolveMS(context);
		}
	}

	public void Render(Renderer renderer, float elapsed, DeferredScene defScene)
	{
		DeviceContext deviceContext = renderer.DeviceContext;
		HDRShader hDRShader = EnsureShader(renderer);
		if (hDRShader != null)
		{
			Renderer = renderer;
			ElapsedTime = elapsed;
			DeferredScene = defScene;
			ResolvePrimaryMS(deviceContext, defScene);
			deviceContext.OutputMerger.SetRenderTargets((RenderTargetView)null);
			if (!FixedDiagnosticExposure) ProcessLuminance(deviceContext, hDRShader);
			ProcessBloom(deviceContext, hDRShader);
			renderer.SetFinalOutputRenderTarget(deviceContext);
			deviceContext.OutputMerger.SetBlendState(renderer.RenderStates.BSDisabled, null, uint.MaxValue);
			FinalPass(deviceContext, hDRShader);
		}
	}

	private void ProcessLuminance(DeviceContext context, HDRShader shader)
	{
		HDRShaderCommonVars commonVars = shader.CommonVars;
		HDRShaderBlendVars blendVars = shader.BlendVars;
		ShaderResourceView sceneColourSRV = SceneColourSRV;
		var (num, num2) = GetReductionDispatch(Width, Height);
		commonVars.DimX.Set(num);
		commonVars.DimY.Set(num2);
		commonVars.Width.Set((uint)Width);
		commonVars.Height.Set((uint)Height);
		Compute(context, shader.LumReduce1DCS, commonVars, Reduction0.UAVs, (int)num, (int)num2, 1, sceneColourSRV, null);
		uint num3 = num * num2;
		uint num4 = num3;
		num3 = (uint)Math.Ceiling((float)num3 / 128f);
		if (num4 > 1)
		{
			while (true)
			{
				commonVars.DimX.Set(num4);
				commonVars.DimY.Set(num3);
				commonVars.Width.Set(0);
				commonVars.Height.Set(0);
				Compute(context, shader.LumReduce0DCS, commonVars, Reduction1.UAVs, (int)num3, 1, 1, Reduction0.SRV, null);
				num4 = num3;
				num3 = (uint)Math.Ceiling((float)num3 / 128f);
				if (num4 == 1)
				{
					break;
				}
				GpuDBuffer<float> reduction = Reduction0;
				Reduction0 = Reduction1;
				Reduction1 = reduction;
			}
		}
		else
		{
			GpuDBuffer<float> reduction2 = Reduction0;
			Reduction0 = Reduction1;
			Reduction1 = reduction2;
		}
		Vector4 f = new Vector4(Math.Min(ElapsedTime * LumBlendSpeed.GetFloat(), 1f));
		blendVars.Blend.Set(ref f);
		Compute(context, shader.LumBlendCS, blendVars, LumBlendResult.UAVs, 1, 1, 1, Reduction1.SRV, null);
	}

	private void ProcessBloom(DeviceContext context, HDRShader shader)
	{
		int num = Width / 8;
		int num2 = Height / 8;
		if (EnableBloom.GetBool())
		{
			ShaderResourceView sceneColourSRV = SceneColourSRV;
			int x = (int)Math.Ceiling((float)num / 114f);
			int y = (int)Math.Ceiling((float)num2 / 114f);
			HDRShaderBloomVars bloomVars = shader.BloomVars;
			bloomVars.BrightThreshold.Set(BrightThreshold);
			bloomVars.HOutputWidth.Set((uint)num);
			bloomVars.HInputSizeX.Set(Width);
			bloomVars.HInputSizeY.Set(Height);
			bloomVars.VOutputSizeX.Set(num);
			bloomVars.VOutputSizeY.Set(num2);
			bloomVars.VInputSizeX.Set(num);
			bloomVars.VInputSizeY.Set(num2);
			Compute(context, shader.BloomHCS, bloomVars, Bloom1.UAVs, x, num2, 1, sceneColourSRV, LumBlendResult.SRV);
			Compute(context, shader.BloomVCS, bloomVars, Bloom0.UAVs, num, y, 1, Bloom1.SRV, LumBlendResult.SRV);
		}
		CopyPixels(context, shader, num, num2, Bloom0.SRV, Bloom.RTV);
	}

	private void FinalPass(DeviceContext context, HDRShader shader)
	{
		context.Rasterizer.SetViewport(Viewport);
		context.VertexShader.Set(shader.FinalVS.Shader);
		context.PixelShader.Set(shader.FinalPS.Shader);
		ShaderResourceView sceneColourSRV = SceneColourSRV;
		HDRShaderFinalVars finalVars = shader.FinalVars;
		RenderStates renderStates = Renderer.RenderStates;
		RenderableMesh fullscreenQuad = Renderer.RenderShapes.FullscreenQuad;
		context.PixelShader.SetShaderResource(0, sceneColourSRV);
		context.PixelShader.SetShaderResource(1, LumBlendResult.SRV);
		context.PixelShader.SetShaderResource(2, EnableBloom.GetBool() ? Bloom.SRV : null);
		float f = (FullPixelReduction ? (1f / (float)(Width * Height)) : 0.00015241579f);
		finalVars.InvPixelCount.Set(f);
		finalVars.LuminanceMin.Set(MathF.Max(MinLuminance, MinLuminanceSetting.GetFloat()));
		finalVars.LuminanceMax.Set(MaxLuminance);
		finalVars.BloomAmount.Set(BloomAmount);
		finalVars.FlareAmount.Set(FlareAmount);
		finalVars.FlareThreshold.Set(FlareThreshold);
		finalVars.FlareCount.Set(EnableFlares.GetBool() ? FlareCount : 0u);
		finalVars.TonemapMode.Set((uint)TonemapModeSetting.GetDropdownIndex());
		finalVars.FlareColours.SetArray(FlareColours);
		finalVars.FlareParams.SetArray(FlareParams);
		finalVars.Update(context);
		context.PixelShader.SetConstantBuffer(0, finalVars.Buffer);
		context.PixelShader.SetSampler(0, renderStates.SSClampPoint);
		context.PixelShader.SetSampler(1, renderStates.SSClampLinear);
		context.InputAssembler.InputLayout = shader.FinalVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
		fullscreenQuad.Render(context);
		context.VertexShader.Set(null);
		context.PixelShader.Set(null);
		context.PixelShader.SetShaderResource(0, null);
		context.PixelShader.SetShaderResource(1, null);
		context.PixelShader.SetShaderResource(2, null);
		context.PixelShader.SetSampler(0, null);
		context.PixelShader.SetSampler(1, null);
	}

	private void Compute(DeviceContext context, ShaderCodeCS cs, ShaderVarBuffer constantBuffer, UnorderedAccessView[] unorderedAccessView, int X, int Y, int Z, ShaderResourceView resourceView0, ShaderResourceView resourceView1)
	{
		context.ComputeShader.Set(cs.Shader);
		context.ComputeShader.SetShaderResource(0, resourceView0);
		context.ComputeShader.SetShaderResource(1, resourceView1);
		context.ComputeShader.SetUnorderedAccessViews(0, unorderedAccessView, GpuBuffer.UAVInitialCounts);
		if (constantBuffer != null)
		{
			if (constantBuffer.IsDirty)
			{
				constantBuffer.Update(context);
			}
			context.ComputeShader.SetConstantBuffer(0, constantBuffer.Buffer);
		}
		context.Dispatch(X, Y, Z);
		context.ComputeShader.SetUnorderedAccessViews(0, GpuBuffer.UAVNull, GpuBuffer.UAVInitialCounts);
		context.ComputeShader.SetShaderResource(0, null);
		context.ComputeShader.SetShaderResource(1, null);
		context.ComputeShader.SetConstantBuffer(0, null);
	}

	private void CopyPixels(DeviceContext context, HDRShader shader, int w, int h, ShaderResourceView fromSRV, RenderTargetView toRTV)
	{
		HDRShaderCommonVars commonVars = shader.CommonVars;
		RenderableMesh fullscreenQuad = Renderer.RenderShapes.FullscreenQuad;
		context.VertexShader.Set(shader.CopyVS.Shader);
		context.PixelShader.Set(shader.CopyPS.Shader);
		context.PixelShader.SetShaderResource(0, fromSRV);
		context.OutputMerger.SetRenderTargets(toRTV);
		commonVars.DimX.Set((uint)w);
		commonVars.DimY.Set((uint)h);
		commonVars.Update(context);
		context.PixelShader.SetConstantBuffer(0, commonVars.Buffer);
		Viewport viewport = new Viewport(0f, 0f, Width, Height, 0f, 1f);
		context.Rasterizer.SetViewport(viewport);
		context.InputAssembler.InputLayout = shader.FinalVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
		fullscreenQuad.Render(context);
	}
}
