using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.Shaders;
using SharpDX.DXGI;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class EnvironmentMap : CubeMap
{
	public static readonly int EnvMapSize = 256;

	public SamplerState IrradianceSampler;

	public GpuCubeTexture IrradianceCube;

	public Viewport IrradianceViewport;

	public static readonly int IrradianceSize = 32;

	/// <summary>The light of a room: as strong as the sky's, with no colour and almost the same from every side.</summary>
	public GpuCubeTexture IndoorCube;

	public static readonly int IndoorSize = 8;

	public SamplerState SplitSumSampler;

	public GpuCubeTexture SplitSumCube;

	public Viewport SplitSumViewport;

	public static readonly int SplitSumSize = 128;

	public static readonly int SplitSumMips = 5;

	public SamplerState BRDFSampler;

	public GpuTexture BRDFMap;

	public Viewport BRDFViewport;

	public static readonly int BRDFMapSize = 512;

	public bool BRDFInitialised;

	private EnvironmentMapShader EnvMapShader = CoreShaders.Get<EnvironmentMapShader>();

	public static Setting AutoUpdateSetting = Settings.Register("Render.EnvMap.AutoUpdate", SettingType.Bool, false);

	public static long EstimateVramUsage()
	{
		return 0 + CubeMap.EstimateVramUsage(EnvMapSize, Format.R32G32B32A32_Float) + GpuCubeTexture.EstimateVramUsage(IrradianceSize, Format.R32G32B32A32_Float) + GpuCubeTexture.EstimateVramUsage(SplitSumSize, Format.R32G32B32A32_Float, SplitSumMips) + GpuTexture.EstimateVramUsage(BRDFMapSize, BRDFMapSize, Format.R16G16_Float);
	}

	public EnvironmentMap(SharpDX.Direct3D11.Device device)
		: base(device, EnvMapSize, Format.R32G32B32A32_Float)
	{
	}

	public override void CreateBuffers()
	{
		base.CreateBuffers();
		ColourF colourF = new ColourF(0f, 0f, 0f, 0f);
		Comparison comparisonFunc = Comparison.Always;
		IrradianceSampler = DXUtility.CreateSamplerState(Device, TextureAddressMode.Clamp, colourF, comparisonFunc, Filter.MinMagMipLinear, 0, float.MaxValue, 0f, 0f);
		IrradianceViewport = new Viewport(0f, 0f, IrradianceSize, IrradianceSize, 0f, 1f);
		IrradianceCube = new GpuCubeTexture(Device, IrradianceSize, Format.R32G32B32A32_Float);
		VramUsage += IrradianceCube.VramUsage;
		IndoorCube = new GpuCubeTexture(Device, IndoorSize, Format.R32G32B32A32_Float);
		VramUsage += IndoorCube.VramUsage;
		SplitSumSampler = DXUtility.CreateSamplerState(Device, TextureAddressMode.Clamp, colourF, comparisonFunc, Filter.MinMagMipLinear, 0, SplitSumMips - 1, 0f, 0f);
		SplitSumViewport = new Viewport(0f, 0f, SplitSumSize, SplitSumSize, 0f, 1f);
		SplitSumCube = new GpuCubeTexture(Device, SplitSumSize, Format.R32G32B32A32_Float, SplitSumMips);
		VramUsage += SplitSumCube.VramUsage;
		BRDFSampler = DXUtility.CreateSamplerState(Device, TextureAddressMode.Clamp, colourF, comparisonFunc, Filter.MinMagMipLinear, 0, float.MaxValue, 0f, 0f);
		BRDFViewport = new Viewport(0f, 0f, BRDFMapSize, BRDFMapSize, 0f, 1f);
		BRDFMap = new GpuTexture(Device, BRDFMapSize, BRDFMapSize, Format.R16G16_Float);
		BRDFInitialised = false;
		VramUsage += BRDFMap.VramUsage;
	}

	public override void DisposeBuffers()
	{
		base.DisposeBuffers();
		if (IrradianceSampler != null)
		{
			IrradianceSampler.Dispose();
			IrradianceSampler = null;
		}
		if (IrradianceCube != null)
		{
			IrradianceCube.Dispose();
			IrradianceCube = null;
		}
		IndoorCube?.Dispose();
		IndoorCube = null;
		if (SplitSumSampler != null)
		{
			SplitSumSampler.Dispose();
			SplitSumSampler = null;
		}
		if (SplitSumCube != null)
		{
			SplitSumCube.Dispose();
			SplitSumCube = null;
		}
		if (BRDFSampler != null)
		{
			BRDFSampler.Dispose();
			BRDFSampler = null;
		}
		if (BRDFMap != null)
		{
			BRDFMap.Dispose();
			BRDFMap = null;
			BRDFInitialised = false;
		}
		VramUsage = 0L;
	}

	public EnvironmentMapShader EnsureShader(Renderer renderer)
	{
		RenderableShader renderableShader = renderer.RenderableCache.GetRenderableShader(EnvMapShader);
		if (renderableShader == null || !renderableShader.IsLoaded)
		{
			return null;
		}
		return renderableShader.Shader as EnvironmentMapShader;
	}

	public void Initialise(Renderer renderer, DeviceContext context)
	{
		ComputeBRDF(renderer, context);
	}

	public override void CubeMapFaceCompleted(Renderer renderer, DeviceContext context, RenderableSceneView face)
	{
		if (TryCompleteFace(renderer, context, face) && AllFacesCompleted)
		{
			ComputeIrradiance(renderer, context);
			ComputeIndoor(renderer, context);
			ComputeSplitSum(renderer, context);
			if (!BRDFInitialised)
			{
				ComputeBRDF(renderer, context);
			}
		}
	}

	private void ComputeIrradiance(Renderer renderer, DeviceContext context)
	{
		EnvironmentMapShader environmentMapShader = EnsureShader(renderer);
		if (environmentMapShader != null)
		{
			renderer.SetShaderState(context, in ShaderState.SolidAddNoDepth, force: true);
			RenderableMesh fullscreenQuad = renderer.RenderShapes.FullscreenQuad;
			int num = 64;
			float y = 1f / (float)num;
			Vector4 f = new Vector4(num, y, 0f, 0f);
			DrawDiffuseCube(environmentMapShader, environmentMapShader.IrradiancePS, PrimaryCube, PrimarySampler, IrradianceCube, IrradianceViewport, fullscreenQuad, f, num, context);
		}
	}

	private void ComputeIndoor(Renderer renderer, DeviceContext context)
	{
		if (EnsureShader(renderer) is not { IndoorPS: not null } shader) return;
		renderer.SetShaderState(context, in ShaderState.SolidNoBlendNoDepth, force: true);
		DrawDiffuseCube(shader, shader.IndoorPS, IrradianceCube, IrradianceSampler, IndoorCube, new Viewport(0f, 0f, IndoorSize, IndoorSize, 0f, 1f), renderer.RenderShapes.FullscreenQuad, Vector4.UnitX, 1, context);
	}

	private void DrawDiffuseCube(EnvironmentMapShader environmentMapShader, ShaderCodePS code, GpuCubeTexture from, SamplerState sampler, GpuCubeTexture to, Viewport viewport,
		RenderableMesh fullscreenQuad, Vector4 f, int num, DeviceContext context)
	{
		Vector3 vector = new Vector3(1f, 1f, -1f);
		to.Clear(context, new ColourF(0f, 0f, 0f, 0f));
		for (int i = 0; i < 6; i++)
		{
			to.SetRenderTarget(context, i);
			context.Rasterizer.SetViewport(viewport);
			Vector3 vector2 = CubeMap.CubemapFwd[i];
			Vector3 vector3 = CubeMap.CubemapUp[i];
			Vector3 vector4 = Vector3.Cross(vector3, vector2);
			Matrix4x4 m = default;
			m.Row1(new Vector4(vector4 * vector, 0f));
			m.Row2(new Vector4(vector3 * vector, 0f));
			m.Row3(new Vector4(vector2 * vector, 0f));
			m.Row4(Vector4.UnitW);
			EnvironmentMapShaderVars vars = environmentMapShader.Vars;
			vars.View.Set(ref m);
			vars.SampleCountMult.Set(ref f);
			vars.Update(context);
			context.VertexShader.Set(environmentMapShader.IrradianceVS.Shader);
			context.VertexShader.SetConstantBuffer(0, vars.Buffer);
			context.PixelShader.Set(code.Shader);
			context.PixelShader.SetConstantBuffer(0, vars.Buffer);
			context.PixelShader.SetShaderResource(0, from.SRV);
			context.PixelShader.SetSampler(0, sampler);
			context.InputAssembler.InputLayout = environmentMapShader.IrradianceVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
			fullscreenQuad.RenderInstanced(context, num);
		}
		context.VertexShader.SetConstantBuffer(0, null);
		context.VertexShader.Set(null);
		context.PixelShader.SetConstantBuffer(0, null);
		context.PixelShader.SetShaderResource(0, null);
		context.PixelShader.SetSampler(0, null);
		context.PixelShader.Set(null);
		context.OutputMerger.SetRenderTargets((RenderTargetView)null);
	}

	private void ComputeSplitSum(Renderer renderer, DeviceContext context)
	{
		EnvironmentMapShader environmentMapShader = EnsureShader(renderer);
		if (environmentMapShader == null)
		{
			return;
		}
		renderer.SetShaderState(context, in ShaderState.SolidNoBlendNoDepth, force: true);
		RenderableMesh fullscreenQuad = renderer.RenderShapes.FullscreenQuad;
		Vector3 vector = new Vector3(1f, 1f, -1f);
		SplitSumCube.Clear(context, new ColourF(0f, 0f, 0f, 0f));
		for (int i = 0; i < SplitSumMips; i++)
		{
			int num = 1024;
			switch (i)
			{
			case 0:
				num = 1;
				break;
			case 1:
				num = 512;
				break;
			}
			float y = 1f / (float)num;
			Vector4 f = new Vector4(num, y, 0f, 0f);
			int num2 = SplitSumSize >> i;
			SplitSumViewport.Width = num2;
			SplitSumViewport.Height = num2;
			f.Z = (float)i / (float)(SplitSumMips - 1);
			for (int j = 0; j < 6; j++)
			{
				SplitSumCube.SetRenderTarget(context, j, i);
				context.Rasterizer.SetViewport(SplitSumViewport);
				Vector3 vector2 = CubeMap.CubemapFwd[j];
				Vector3 vector3 = CubeMap.CubemapUp[j];
				Vector3 vector4 = Vector3.Cross(vector3, vector2);
				Matrix4x4 m = default;
				m.Row1(new Vector4(vector4 * vector, 0f));
				m.Row2(new Vector4(vector3 * vector, 0f));
				m.Row3(new Vector4(vector2 * vector, 0f));
				m.Row4(Vector4.UnitW);
				EnvironmentMapShaderVars vars = environmentMapShader.Vars;
				vars.View.Set(ref m);
				vars.SampleCountMult.Set(ref f);
				vars.Update(context);
				context.VertexShader.Set(environmentMapShader.SplitSumVS.Shader);
				context.VertexShader.SetConstantBuffer(0, vars.Buffer);
				context.PixelShader.Set(environmentMapShader.SplitSumPS.Shader);
				context.PixelShader.SetConstantBuffer(0, vars.Buffer);
				context.PixelShader.SetShaderResource(0, PrimaryCube.SRV);
				context.PixelShader.SetSampler(0, PrimarySampler);
				context.InputAssembler.InputLayout = environmentMapShader.SplitSumVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
				fullscreenQuad.Render(context);
			}
		}
		context.VertexShader.SetConstantBuffer(0, null);
		context.VertexShader.Set(null);
		context.PixelShader.SetConstantBuffer(0, null);
		context.PixelShader.SetShaderResource(0, null);
		context.PixelShader.SetSampler(0, null);
		context.PixelShader.Set(null);
		context.OutputMerger.SetRenderTargets((RenderTargetView)null);
	}

	private void ComputeBRDF(Renderer renderer, DeviceContext context)
	{
		EnvironmentMapShader environmentMapShader = EnsureShader(renderer);
		if (environmentMapShader != null)
		{
			RenderableMesh fullscreenQuad = renderer.RenderShapes.FullscreenQuad;
			BRDFMap.SetRenderTarget(context);
			context.Rasterizer.SetViewport(BRDFViewport);
			renderer.SetShaderState(context, in ShaderState.SolidNoBlendNoDepth, force: true);
			context.VertexShader.Set(environmentMapShader.BRDFVS.Shader);
			context.PixelShader.Set(environmentMapShader.BRDFPS.Shader);
			context.InputAssembler.InputLayout = environmentMapShader.BRDFVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
			fullscreenQuad.Render(context);
			context.VertexShader.Set(null);
			context.PixelShader.Set(null);
			context.OutputMerger.SetRenderTargets((RenderTargetView)null);
			BRDFInitialised = true;
		}
	}
}
