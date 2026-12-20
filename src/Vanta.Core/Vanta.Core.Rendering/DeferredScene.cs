using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.Shaders;
using SharpDX.DXGI;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class DeferredScene
{
	private SharpDX.Direct3D11.Device Device;

	public int Width;

	public int Height;

	public int SSAASampleCount;

	public int MSAASampleCount;

	private Viewport Viewport;

	private PixelShader DebugSampleShader;
	private PixelShader ReflectionCompositeShader;
	private bool HasReflectionInputs;

	internal int? ActiveDebugSample { get; private set; }
	internal bool ScreenSpaceReflectionsApplied { get; private set; }

	private static readonly Lazy<byte[]> DebugSampleBytecode = new(() => VantaTwoLayerShader.CompileSource("""
		cbuffer DebugVars : register(b0)
		{
			uint SampleIndex;
			float SampleMult;
			uint DepthDisplay;
			uint AlphaDisplay;
		};
		Texture2DMS<float4> Source : register(t0);
		float4 Main(float4 position : SV_Position) : SV_Target
		{
			float4 value = Source.Load(int2(position.xy), SampleIndex);
			return float4(DepthDisplay == 1 ? value.xxx : value.rgb, 1);
		}
		""", "VantaDeferredDebugSample", "ps_5_0"));

	private static readonly Lazy<byte[]> ReflectionCompositeBytecode = new(() => VantaTwoLayerShader.CompileSource("""
		Texture2D<float4> Trace : register(t0);
		Texture2D<float4> SceneSnapshot : register(t1);
		Texture2DMS<float4> Material : register(t2);
		SamplerState SceneSampler : register(s0);

		float4 Main(float4 position : SV_Position) : SV_Target
		{
			int2 pixel = int2(position.xy);
			float4 surface = SceneSnapshot.Load(int3(pixel, 0));
			float3 trace = Trace.Load(int3(pixel, 0)).xyz;
			if (trace.z <= 0.0)
				return surface;

			// Match the material channels decoded by the existing ambient-light shader.
			float2 material = Material.Load(pixel, 0).xy;
			float2 edge = min(trace.xy, 1.0 - trace.xy);
			float edgeFade = saturate(min(edge.x, edge.y) * 20.0);
			float strength = material.x * material.x * lerp(0.04, 0.60, material.y) * edgeFade;
			float3 reflected = SceneSnapshot.SampleLevel(SceneSampler, trace.xy, 0).rgb;
			return float4(lerp(surface.rgb, reflected, strength), surface.a);
		}
		""", "VantaReflectionComposite", "ps_5_0"));

	public static Format[] GBufferFormats = new Format[4]
	{
		Format.R8G8B8A8_UNorm,
		Format.R16G16B16A16_UNorm,
		Format.R8G8B8A8_UNorm,
		Format.R8G8B8A8_UNorm
	};

	public GpuMultiTexture GBuffers;

	public GpuTexture SceneColour;

	public GpuTexture SceneDepth;

	public GpuTexture SceneHiZ;

	public GpuTexture SSRMain;

	public GpuTexture SSRBlur;

	private ShaderResourceView RefractionSnapshot;

	public ShaderResourceView RefractionSceneColour => RefractionSnapshot ?? SceneColour?.SRV;

	public GpuTexture SSRTemp;

	public GpuTexture SSAOMain;

	public GpuTexture SSAOBlur;

	public SamplerState SSAOSampler;

	public Vector2 SSAOOffset;

	private Viewport SSAOViewport;
	private int SSAOAllocatedDownscale = 1;
	private int SSAOKernelCount;

	private Vector4[] SSAOSamples;

	private Vector4[] SSAONoise;

	public long VramUsage;

	private DeferredShader DeferredShader = CoreShaders.Get<DeferredShader>();

	public static Setting SSREnable = Settings.Register("Render.SSREnable", SettingType.Bool, true);

	public static Setting SSAOEnable = Settings.Register("Render.SSAOEnable", SettingType.Bool, true);

	public static Setting SSAOStrength = Settings.Register("Render.SSAOStrength", SettingType.Float, 1f);

	public static Setting SSAODownscale = Settings.Register("Render.SSAODownscale", SettingType.Int, 1, requireRestart: true);

	public static Setting SSAOSampleCount = Settings.Register("Render.SSAOSampleCount", SettingType.Int, 32, requireRestart: true);

	public static Setting SSAOSampleRadius = Settings.Register("Render.SSAOSampleRadius", SettingType.Float, 0.4f);

	public static Setting SSAODistanceBias = Settings.Register("Render.SSAODistanceBias", SettingType.Float, 1f);

	public static Setting DebugOutput = Settings.Register("Render.DebugOutput", SettingType.String, "");

	public static readonly string[] DebugOutputOptions = new string[13]
	{
		"None", "Albedo", "Normals", "Specular", "Irradiance", "Depth", "SSAO.main", "SSAO.blur", "SSR", "Albedo.a",
		"Normals.a", "Specular.a", "Irradiance.a"
	};

	private static int EffectiveSSAODownscale(int width, int height)
	{
		// The factor must produce at least one pixel and agree with the shader coordinates.
		return Math.Clamp(SSAODownscale.GetInt(), 1, Math.Max(1, Math.Max(width, height)));
	}

	public static long EstimateVramUsage(int width, int height, int ssaaSampleCount, int msaaSampleCount)
	{
		if (msaaSampleCount < 0)
		{
			msaaSampleCount = Renderer.MultiSampleCount.GetInt();
		}
		width *= ssaaSampleCount;
		height *= ssaaSampleCount;
		int num = EffectiveSSAODownscale(width, height);
		int w = Math.Max(1, width / num);
		int h = Math.Max(1, height / num);
		return GpuMultiTexture.EstimateVramUsage(width, height, GBufferFormats, depth: true, Format.D32_Float, msaaSampleCount) + GpuTexture.EstimateVramUsage(width, height, Format.R32G32B32A32_Float, 1, depth: true, Format.D32_Float) + GpuTexture.EstimateVramUsage(width, height, Format.R32_Float) + GpuTexture.EstimateVramUsage(width, height, Format.R32_Float, 1, depth: false, Format.Unknown, msonly: false, GpuTexture.GetMipChainSize(width, height, 4)) + GpuTexture.EstimateVramUsage(width, height, Format.R16G16B16A16_Float) + GpuTexture.EstimateVramUsage(width, height, Format.R32G32B32A32_Float, 1, depth: false, Format.Unknown, msonly: false, GpuTexture.GetMipChainSize(width, height)) + GpuTexture.EstimateVramUsage(Math.Max(1, width / 2), Math.Max(1, height / 2), Format.R32G32B32A32_Float) + GpuTexture.EstimateVramUsage(w, h, Format.R8_UNorm) * 2;
	}

	public DeferredScene(SharpDX.Direct3D11.Device device, int width, int height, int ssaaSampleCount, int msaaSampleCount)
	{
		if (msaaSampleCount < 0)
		{
			msaaSampleCount = Renderer.MultiSampleCount.GetInt();
		}
		Device = device;
		SSAASampleCount = ssaaSampleCount;
		MSAASampleCount = msaaSampleCount;
		CreateBuffers(width, height);
	}

	public void Dispose()
	{
		DisposeBuffers();
	}

	public void CreateBuffers(int width, int height)
	{
		DisposeBuffers();
		Width = width * SSAASampleCount;
		Height = height * SSAASampleCount;
		Viewport = new Viewport(0f, 0f, Width, Height, 0f, 1f);
		GBuffers = new GpuMultiTexture(Device, Width, Height, GBufferFormats, depth: true, Format.D32_Float, MSAASampleCount);
		VramUsage += GBuffers.VramUsage;
		SceneColour = new GpuTexture(Device, Width, Height, Format.R32G32B32A32_Float, 1, 0, depth: true, Format.D32_Float);
		VramUsage += SceneColour.VramUsage;
		SceneDepth = new GpuTexture(Device, Width, Height, Format.R32_Float);
		VramUsage += SceneDepth.VramUsage;
		SceneHiZ = new GpuTexture(Device, Width, Height, Format.R32_Float, 1, 0, depth: false, Format.Unknown, msonly: false, GpuTexture.GetMipChainSize(Width, Height, 4));
		VramUsage += SceneHiZ.VramUsage;
		SSRMain = new GpuTexture(Device, Width, Height, Format.R16G16B16A16_Float);
		VramUsage += SSRMain.VramUsage;
		SSRBlur = new GpuTexture(Device, Width, Height, Format.R32G32B32A32_Float, 1, 0, depth: false, Format.Unknown, msonly: false, GpuTexture.GetMipChainSize(Width, Height));
		VramUsage += SSRBlur.VramUsage;
		SSRTemp = new GpuTexture(Device, Math.Max(1, Width / 2), Math.Max(1, Height / 2), Format.R32G32B32A32_Float);
		VramUsage += SSRTemp.VramUsage;
		SSAOAllocatedDownscale = EffectiveSSAODownscale(Width, Height);
		int num = SSAOAllocatedDownscale;
		int num2 = Math.Max(1, Width / num);
		int num3 = Math.Max(1, Height / num);
		SSAOOffset = new Vector2(0.5f / (float)num2, 0.5f / (float)num3);
		SSAOViewport = new Viewport(0f, 0f, num2, num3, 0f, 1f);
		SSAOMain = new GpuTexture(Device, num2, num3, Format.R8_UNorm);
		SSAOBlur = new GpuTexture(Device, num2, num3, Format.R8_UNorm);
		VramUsage += SSAOMain.VramUsage + SSAOBlur.VramUsage;
	}

	public void DisposeBuffers()
	{
		DebugSampleShader?.Dispose();
		DebugSampleShader = null;
		ReflectionCompositeShader?.Dispose();
		ReflectionCompositeShader = null;
		if (GBuffers != null)
		{
			GBuffers.Dispose();
			GBuffers = null;
		}
		if (SceneColour != null)
		{
			SceneColour.Dispose();
			SceneColour = null;
		}
		if (SceneDepth != null)
		{
			SceneDepth.Dispose();
			SceneDepth = null;
		}
		if (SceneHiZ != null)
		{
			SceneHiZ.Dispose();
			SceneHiZ = null;
		}
		if (SSRMain != null)
		{
			SSRMain.Dispose();
			SSRMain = null;
		}
		if (SSRBlur != null)
		{
			SSRBlur.Dispose();
			SSRBlur = null;
		}
		if (SSRTemp != null)
		{
			SSRTemp.Dispose();
			SSRTemp = null;
		}
		if (SSAOMain != null)
		{
			SSAOMain.Dispose();
			SSAOMain = null;
		}
		if (SSAOBlur != null)
		{
			SSAOBlur.Dispose();
			SSAOBlur = null;
		}
		RefractionSnapshot = null;
		HasReflectionInputs = false;
		ScreenSpaceReflectionsApplied = false;
		VramUsage = 0L;
	}

	public void Clear(DeviceContext context)
	{
		RefractionSnapshot = null;
		HasReflectionInputs = false;
		ScreenSpaceReflectionsApplied = false;
		GBuffers.Clear(context, new ColourF(0f, 0f, 0f, 0f));
		SceneColour.Clear(context, new ColourF(0f, 0f, 0f, 0f));
		SSAOBlur.Clear(context, new ColourF(0f, 0f, 0f, 0f));
	}

	public void ClearDepth(DeviceContext context)
	{
		GBuffers.ClearDepth(context);
		SceneColour.ClearDepth(context);
	}

	public void SetGBuffers(DeviceContext context)
	{
		GBuffers.SetRenderTargets(context);
		context.Rasterizer.SetViewport(Viewport);
	}

	public void SetSceneColour(DeviceContext context)
	{
		SceneColour.SetRenderTarget(context);
		context.Rasterizer.SetViewport(Viewport);
	}

	public DeferredShader EnsureShader(Renderer renderer)
	{
		RenderableShader renderableShader = renderer.RenderableCache.GetRenderableShader(DeferredShader);
		if (renderableShader == null || !renderableShader.IsLoaded)
		{
			return null;
		}
		return renderableShader.Shader as DeferredShader;
	}

	public bool RenderDebugOutput(Renderer renderer, DeviceContext context)
	{
		ActiveDebugSample = null;
		var (text, sample) = VantaDiagnostics.DeferredDebugSelection;
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}
		int num = 0;
		uint num2 = 0u;
		uint u = 0u;
		bool flag = false;
		bool flag2 = false;
		bool flag3 = false;
		int num3 = MSAASampleCount;
		switch (text)
		{
		default:
			return false;
		case "albo.a":
		case "albo a":
		case "Albedo.a":
			u = 1u;
			break;
		case "norm":
		case "1":
		case "Normals":
		case "normals":
			num = 1;
			break;
		case "norm.a":
		case "norm a":
		case "Normals.a":
			num = 1;
			u = 1u;
			break;
		case "spec":
		case "2":
		case "specular":
		case "Specular":
			num = 2;
			break;
		case "spec.a":
		case "spec a":
		case "Specular.a":
			num = 2;
			u = 1u;
			break;
		case "irra":
		case "3":
		case "Irradiance":
		case "irradiance":
			num = 3;
			break;
		case "irra.a":
		case "irra a":
		case "Irradiance.a":
			num = 3;
			u = 1u;
			break;
		case "4":
		case "Depth":
		case "depth":
			num2 = 1u;
			break;
		case "ssao":
		case "SSAO":
		case "5":
		case "SSAO.main":
		case "ssao.main":
			flag = true;
			num3 = 1;
			num2 = 2u;
			u = (uint)SSAOAllocatedDownscale;
			break;
		case "6":
		case "SSAO.blur":
		case "ssao.blur":
			flag2 = true;
			num3 = 1;
			num2 = 2u;
			u = (uint)SSAOAllocatedDownscale;
			break;
		case "ssr":
		case "SSR":
		case "7":
		case "ssr.main":
		case "SSR.main":
			flag3 = true;
			num3 = 1;
			break;
		case "albo":
		case "0":
		case "Albedo":
		case "albedo":
			break;
		}
		ShaderResourceView resourceView = ((num2 == 1) ? GBuffers.DepthSRV : GBuffers.SRVs[num]);
		if (flag)
		{
			resourceView = SSAOMain.SRV;
		}
		if (flag2)
		{
			resourceView = SSAOBlur.SRV;
		}
		if (flag3)
		{
			resourceView = ScreenSpaceReflectionsApplied ? SSRMain.SRV : null;
		}
		SetSceneColour(context);
		SceneColour.ClearDepth(context);
		CommonShaders commonShaders = renderer.CommonShaders;
		RenderableMesh fullscreenQuad = renderer.RenderShapes.FullscreenQuad;
		RenderStates renderStates = renderer.RenderStates;
		CommonShaderCopyDebugVars copyDebugVars = commonShaders.CopyDebugVars;
		bool showSample = num3 > 1 && sample is int index && index < num3
			&& Device.FeatureLevel >= SharpDX.Direct3D.FeatureLevel.Level_11_0;
		if (showSample && DebugSampleShader == null && DebugSampleBytecode.Value is { } bytecode)
			DebugSampleShader = new PixelShader(Device, bytecode);
		bool useSampleShader = showSample && DebugSampleShader != null;
		copyDebugVars.SampleCount.Set((uint)(useSampleShader ? sample.Value : num3));
		copyDebugVars.SampleMult.Set(1f / (float)(num3 * num3));
		copyDebugVars.DepthDisplay.Set(num2);
		copyDebugVars.AlphaDisplay.Set(u);
		copyDebugVars.Update(context);
		context.OutputMerger.SetDepthStencilState(renderStates.DSEnabled);
		context.OutputMerger.SetBlendState(renderStates.BSDisabled);
		context.VertexShader.Set(commonShaders.EmptyVS.Shader);
		var debugShader = num3 > 1 ? commonShaders.CopyDebugPSMS.Shader : commonShaders.CopyDebugPS.Shader;
		context.PixelShader.Set(useSampleShader ? DebugSampleShader : debugShader);
		context.PixelShader.SetShaderResource(0, resourceView);
		context.PixelShader.SetConstantBuffer(0, copyDebugVars.Buffer);
		context.InputAssembler.InputLayout = commonShaders.EmptyVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
		fullscreenQuad.Render(context);
		ActiveDebugSample = useSampleShader ? sample : null;
		context.VertexShader.Set(null);
		context.PixelShader.Set(null);
		context.PixelShader.SetShaderResource(0, null);
		context.OutputMerger.SetBlendState(renderStates.BSDefault);
		return true;
	}

	public void LightingPrePass(Renderer renderer, DeviceContext context, RenderableSceneView view)
	{
		HiZPass(renderer, context, view);
		if (view.Type == SceneViewType.Screen)
			renderer.Occlusion?.Capture(renderer, context, view, SceneHiZ.MipSRVs[0], Width, Height);
		ResolveSceneDepth(renderer, context);
		SSAOPass(renderer, context, view);
		SetSceneColour(context);
		HasReflectionInputs = true;
	}

	public void TranslucencyPrePass(Renderer renderer, DeviceContext context, RenderableSceneView view)
	{
		if (view.Type == SceneViewType.Screen && HasReflectionInputs && MSAASampleCount > 1
			&& VantaDiagnostics.ScreenSpaceReflectionsEnabled && SSRBlur != null && SSRMain != null
			&& Device.FeatureLevel >= SharpDX.Direct3D.FeatureLevel.Level_11_0)
		{
			// Snapshot uncomposited lighting. Never sample SceneColour while rendering to it.
			ReflectionCompositeShader ??= ReflectionCompositeBytecode.Value is { } bytes ? new PixelShader(Device, bytes) : null;
			if (ReflectionCompositeShader != null && SSRMainPass(renderer, context, view))
			{
				CopyReflectionSource(renderer, context);
				SSRFinalPass(renderer, context);
				ScreenSpaceReflectionsApplied = true;
			}
		}
		BlurSceneColour(renderer, context, view);
		SetSceneColour(context);
	}

	private void CopyReflectionSource(Renderer renderer, DeviceContext context)
	{
		SSRBlur.SetMipRenderTarget(context, 0);
		context.Rasterizer.SetViewport(Viewport);
		renderer.CopyDirect(context, SceneColour.SRV);
		context.PixelShader.SetShaderResource(0, null);
	}

	public void HiZPass(Renderer renderer, DeviceContext context, RenderableSceneView view)
	{
		DeferredShader deferredShader = EnsureShader(renderer);
		if (deferredShader != null)
		{
			CommonShaders commonShaders = renderer.CommonShaders;
			RenderableMesh fullscreenQuad = renderer.RenderShapes.FullscreenQuad;
			InputLayout inputLayout = commonShaders.EmptyVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
			SceneHiZ.SetMipRenderTarget(context, 0);
			DeferredShaderHiZVars hiZVars = deferredShader.HiZVars;
			RenderableSceneViewProjection localProjection = view.LocalProjection;
			hiZVars.ProjInv.Set(ref localProjection.Params.ProjInvMatrix);
			hiZVars.SampleCount.Set(MSAASampleCount);
			// HiZ samples the physical buffers, including the SSAA scale.
			hiZVars.SceneWidthInv.Set(1f / Width);
			hiZVars.SceneHeightInv.Set(1f / Height);
			hiZVars.Update(context);
			renderer.SetShaderState(context, in ShaderState.SolidNoBlendNoDepth, force: true);
			context.Rasterizer.SetViewport(Viewport);
			context.VertexShader.Set(commonShaders.EmptyVS.Shader);
			context.PixelShader.Set(deferredShader.HiZLinPS.Shader);
			context.PixelShader.SetConstantBuffer(0, hiZVars.Buffer);
			context.PixelShader.SetShaderResource(0, GBuffers.DepthSRV);
			context.InputAssembler.InputLayout = inputLayout;
			fullscreenQuad.Render(context);
			Viewport viewport = Viewport;
			for (int i = 1; i < SceneHiZ.Mips; i++)
			{
				viewport.Width = (int)viewport.Width / 2;
				viewport.Height = (int)viewport.Height / 2;
				SceneHiZ.SetMipRenderTarget(context, i);
				context.Rasterizer.SetViewport(viewport);
				context.VertexShader.Set(commonShaders.EmptyVS.Shader);
				context.PixelShader.Set(deferredShader.HiZMipPS.Shader);
				context.PixelShader.SetShaderResource(0, SceneHiZ.MipSRVs[i - 1]);
				context.InputAssembler.InputLayout = inputLayout;
				fullscreenQuad.Render(context);
			}
		}
	}

	public void ResolveSceneDepth(Renderer renderer, DeviceContext context)
	{
		SceneDepth.SetRenderTarget(context);
		context.Rasterizer.SetViewport(Viewport);
		renderer.CopyDirectMS(context, GBuffers.DepthSRV);
		context.OutputMerger.SetRenderTargets((RenderTargetView)null);
		context.CopyResource(SceneDepth.Texture, SceneColour.Depth);
	}

	public void BlurSceneColour(Renderer renderer, DeviceContext context, RenderableSceneView view)
	{
		RefractionSnapshot = null;
		if (SSRBlur == null || SceneColour == null)
			return;
		// Always snapshot opaque colour before the translucent pass. Without a separate
		// post target, the scene colour SRV would otherwise alias the active RTV.
		CopyReflectionSource(renderer, context);
		RefractionSnapshot = SSRBlur.MipSRVs?[0] ?? SSRBlur.SRV;
		DeferredShader deferredShader = VantaDiagnostics.RefractionBlurEnabled ? EnsureShader(renderer) : null;
		if (deferredShader != null)
		{
			renderer.SetShaderState(context, in ShaderState.SolidNoBlendNoDepth, force: true);
			CommonShaders commonShaders = renderer.CommonShaders;
			RenderableMesh fullscreenQuad = renderer.RenderShapes.FullscreenQuad;
			Viewport viewport = Viewport;
			InputLayout inputLayout = commonShaders.EmptyVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
			for (int i = 1; i < SSRBlur.Mips; i++)
			{
				viewport.Width = (int)viewport.Width / 2;
				viewport.Height = (int)viewport.Height / 2;
				SSRTemp.SetRenderTarget(context);
				context.Rasterizer.SetViewport(viewport);
				context.VertexShader.Set(commonShaders.EmptyVS.Shader);
				context.PixelShader.Set(deferredShader.SSRBlurHPS.Shader);
				context.PixelShader.SetShaderResource(0, SSRBlur.MipSRVs[i - 1]);
				context.InputAssembler.InputLayout = inputLayout;
				fullscreenQuad.Render(context);
				SSRBlur.SetMipRenderTarget(context, i);
				context.Rasterizer.SetViewport(viewport);
				context.VertexShader.Set(commonShaders.EmptyVS.Shader);
				context.PixelShader.Set(deferredShader.SSRBlurVPS.Shader);
				context.PixelShader.SetShaderResource(0, SSRTemp.SRV);
				context.InputAssembler.InputLayout = inputLayout;
				fullscreenQuad.Render(context);
			}
			RefractionSnapshot = SSRBlur.SRV;
		}
		context.VertexShader.Set(null);
		context.PixelShader.Set(null);
		context.PixelShader.SetShaderResource(0, null);
		context.PixelShader.SetShaderResource(1, null);
		context.OutputMerger.SetRenderTargets((RenderTargetView)null);
	}

	private bool SSRMainPass(Renderer renderer, DeviceContext context, RenderableSceneView view)
	{
		DeferredShader deferredShader = EnsureShader(renderer);
		if (deferredShader != null)
		{
			RenderableMesh fullscreenQuad = renderer.RenderShapes.FullscreenQuad;
			DeferredShaderSSRVars sSRVars = deferredShader.SSRVars;
			RenderableSceneViewProjection localProjection = view.LocalProjection;
			sSRVars.View.Set(ref localProjection.Params.ViewMatrix);
			sSRVars.ViewProj.Set(ref localProjection.Params.ViewProjMatrix);
			sSRVars.ViewProjInv.Set(ref localProjection.Params.ViewProjInvMatrix);
			sSRVars.ProjInv.Set(ref localProjection.Params.ProjInvMatrix);
			sSRVars.Proj.Set(ref localProjection.Params.ProjMatrix);
			sSRVars.SampleCount.Set(MSAASampleCount);
			sSRVars.SceneHiZMips.Set(SceneHiZ.Mips);
			// The trace viewport and G-buffer dimensions are physical, not logical.
			sSRVars.SceneWidth.Set(Width);
			sSRVars.SceneHeight.Set(Height);
			sSRVars.SceneWidthInv.Set(1f / Width);
			sSRVars.SceneHeightInv.Set(1f / Height);
			sSRVars.Update(context);
			SSRMain.SetRenderTarget(context);
			renderer.SetShaderState(context, in ShaderState.SolidNoBlendNoDepth, force: true);
			context.Rasterizer.SetViewport(Viewport);
			context.VertexShader.Set(deferredShader.SSRMainVS.Shader);
			context.PixelShader.Set(deferredShader.SSRMainPS.Shader);
			context.PixelShader.SetConstantBuffer(0, sSRVars.Buffer);
			context.PixelShader.SetShaderResource(0, GBuffers.DepthSRV);
			context.PixelShader.SetShaderResource(1, GBuffers.SRVs[1]);
			context.PixelShader.SetShaderResource(2, SceneHiZ.SRV);
			context.InputAssembler.InputLayout = deferredShader.SSRMainVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
			fullscreenQuad.Render(context);
			context.VertexShader.Set(null);
			context.PixelShader.Set(null);
			context.PixelShader.SetConstantBuffer(0, null);
			context.PixelShader.SetShaderResource(0, null);
			context.PixelShader.SetShaderResource(1, null);
			context.PixelShader.SetShaderResource(2, null);
			return true;
		}
		return false;
	}

	private void SSRFinalPass(Renderer renderer, DeviceContext context)
	{
		SetSceneColour(context);
		CommonShaders commonShaders = renderer.CommonShaders;
		RenderableMesh fullscreenQuad = renderer.RenderShapes.FullscreenQuad;
		context.Rasterizer.SetViewport(Viewport);
		renderer.SetShaderState(context, in ShaderState.SolidNoBlendNoDepth, force: true);
		context.VertexShader.Set(commonShaders.EmptyVS.Shader);
		context.PixelShader.Set(ReflectionCompositeShader);
		context.PixelShader.SetShaderResource(0, SSRMain.SRV);
		context.PixelShader.SetShaderResource(1, SSRBlur.MipSRVs?[0] ?? SSRBlur.SRV);
		context.PixelShader.SetShaderResource(2, GBuffers.SRVs[2]);
		context.PixelShader.SetSampler(0, renderer.RenderStates.SSClampLinear);
		context.InputAssembler.InputLayout = commonShaders.EmptyVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
		fullscreenQuad.Render(context);
		context.VertexShader.Set(null);
		context.PixelShader.Set(null);
		context.PixelShader.SetSampler(0, null);
		context.PixelShader.SetShaderResource(0, null);
		context.PixelShader.SetShaderResource(1, null);
		context.PixelShader.SetShaderResource(2, null);
	}

	public void SSAOPass(Renderer renderer, DeviceContext context, RenderableSceneView view)
	{
		DeferredShader deferredShader = EnsureShader(renderer);
		if (deferredShader == null || !VantaDiagnostics.AmbientOcclusionEnabled)
		{
			return;
		}
		RenderStates renderStates = renderer.RenderStates;
		RenderableMesh fullscreenQuad = renderer.RenderShapes.FullscreenQuad;
		SSAOSampler = renderStates.SSClampLinear;
		DeferredShaderSSAOConsts sSAOConsts = deferredShader.SSAOConsts;
		int sampleCount = Math.Clamp(SSAOSampleCount.GetInt(), 1, 64);
		if (SSAOSamples == null || SSAOKernelCount != sampleCount)
		{
			Random random = new Random(19088743);
			SSAOKernelCount = sampleCount;
			SSAOSamples = new Vector4[64];
			for (int i = 0; i < sampleCount; i++)
			{
				Vector3 vector = Vector3.Normalize(new Vector3(random.NextFloat(-1f, 1f), random.NextFloat(-1f, 1f), random.NextFloat(0.8f, 1f)));
				float num2 = (float)i / sampleCount;
				SSAOSamples[i] = new Vector4(vector * (0.1f + 0.9f * num2), 0f);
			}
			SSAONoise = new Vector4[16];
			for (int j = 0; j < 16; j++)
			{
				Vector3 value = new Vector3(random.NextFloat(-1f, 1f), random.NextFloat(-1f, 1f), 0f);
				SSAONoise[j] = new Vector4(Vector3.Normalize(value), 0f);
			}
		}
		// The shader buffer is shared across scene views; rebind the cached kernel every pass.
		sSAOConsts.Noise.SetArray(SSAONoise);
		sSAOConsts.Samples.SetArray(SSAOSamples);
		sSAOConsts.Update(context);
		Vector3 f = new Vector3(SSAOViewport.Width, SSAOViewport.Height, SSAODistanceBias.GetFloat() / Math.Min(SSAOViewport.Width, SSAOViewport.Height));
		DeferredShaderSSAOVars sSAOVars = deferredShader.SSAOVars;
		sSAOVars.View.Set(ref view.LocalProjection.Params.ViewMatrix);
		sSAOVars.ViewProj.Set(ref view.LocalProjection.Params.ProjMatrix);
		sSAOVars.ViewProjInv.Set(ref view.LocalProjection.Params.ProjInvMatrix);
		sSAOVars.SampleRadius.Set(SSAOSampleRadius.GetFloat());
		sSAOVars.SampleCount.Set(sampleCount);
		sSAOVars.SampleMult.Set(1f / sampleCount);
		sSAOVars.Downscale.Set(SSAOAllocatedDownscale);
		sSAOVars.TexelSize.Set(ref f);
		sSAOVars.Strength.Set(SSAOStrength.GetFloat());
		sSAOVars.Update(context);
		renderer.SetShaderState(context, in ShaderState.Solid, force: true);
		ShaderCodeVS sSAOVS = deferredShader.SSAOVS;
		ShaderCodePS shaderCodePS = ((MSAASampleCount > 1) ? deferredShader.SSAOPSMainMS : deferredShader.SSAOPSMain);
		ShaderCodePS sSAOPSBlur = deferredShader.SSAOPSBlur;
		SSAOMain.SetRenderTarget(context);
		context.Rasterizer.SetViewport(SSAOViewport);
		context.VertexShader.Set(sSAOVS.Shader);
		context.PixelShader.Set(shaderCodePS.Shader);
		context.PixelShader.SetConstantBuffer(0, sSAOConsts.Buffer);
		context.PixelShader.SetConstantBuffer(1, sSAOVars.Buffer);
		context.PixelShader.SetShaderResource(0, SceneDepth.SRV);
		context.PixelShader.SetShaderResource(1, GBuffers.SRVs[1]);
		context.PixelShader.SetShaderResource(2, SceneHiZ.SRV);
		context.PixelShader.SetSampler(0, renderStates.SSClampLinear);
		context.InputAssembler.InputLayout = sSAOVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
		fullscreenQuad.Render(context);
		SSAOBlur.SetRenderTarget(context);
		context.Rasterizer.SetViewport(SSAOViewport);
		context.VertexShader.Set(sSAOVS.Shader);
		context.PixelShader.Set(sSAOPSBlur.Shader);
		context.PixelShader.SetConstantBuffer(1, sSAOVars.Buffer);
		context.PixelShader.SetShaderResource(0, SceneDepth.SRV);
		context.PixelShader.SetShaderResource(1, SSAOMain.SRV);
		context.InputAssembler.InputLayout = sSAOVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
		fullscreenQuad.Render(context);
		context.VertexShader.Set(null);
		context.PixelShader.Set(null);
		context.PixelShader.SetSampler(0, null);
		context.PixelShader.SetConstantBuffer(0, null);
		context.PixelShader.SetConstantBuffer(1, null);
		context.PixelShader.SetShaderResource(0, null);
		context.PixelShader.SetShaderResource(1, null);
		context.PixelShader.SetShaderResource(2, null);
	}

	public void SSAAPass(Renderer renderer, DeviceContext context)
	{
		DeferredShader deferredShader = EnsureShader(renderer);
		if (deferredShader != null)
		{
			RenderStates renderStates = renderer.RenderStates;
			RenderableMesh fullscreenQuad = renderer.RenderShapes.FullscreenQuad;
			DeferredShaderSSAAVars sSAAVars = deferredShader.SSAAVars;
			sSAAVars.SampleCount.Set((uint)SSAASampleCount);
			sSAAVars.SampleMult.Set(1f / (float)(SSAASampleCount * SSAASampleCount));
			sSAAVars.TexelSizeX.Set(1f / (float)Width);
			sSAAVars.TexelSizeY.Set(1f / (float)Height);
			sSAAVars.Update(context);
			context.VertexShader.Set(deferredShader.SSAAVS.Shader);
			context.PixelShader.Set(deferredShader.SSAAPS.Shader);
			context.PixelShader.SetShaderResource(0, SceneColour.SRV);
			context.PixelShader.SetSampler(0, renderStates.SSClampPoint);
			context.PixelShader.SetConstantBuffer(0, sSAAVars.Buffer);
			context.InputAssembler.InputLayout = deferredShader.SSAAVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
			fullscreenQuad.Render(context);
			context.VertexShader.Set(null);
			context.PixelShader.Set(null);
			context.PixelShader.SetShaderResource(0, null);
			context.PixelShader.SetSampler(0, null);
		}
	}
}
