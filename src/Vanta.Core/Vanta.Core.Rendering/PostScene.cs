using Vanta.Core.Numerics;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.Shaders;
using SharpDX.DXGI;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class PostScene
{
	public Renderer Renderer;

	public GpuTexture Primary;

	public GpuTexture PrimaryMS;

	public GpuTexture Secondary1;

	public GpuTexture Secondary2;

	private SharpDX.Direct3D11.Device Device;

	private int Width;

	private int Height;

	private int SSAASampleCount;

	private int MSAASampleCount;

	private Viewport Viewport;

	public long VramUsage;

	private PostShader PostShader = CoreShaders.Get<PostShader>();

	private RenderTargetView[] SecondaryRTVs;

	public static long EstimateVramUsage(int width, int height, int ssaaSampleCount, int msaaSampleCount)
	{
		width *= ssaaSampleCount;
		height *= ssaaSampleCount;
		Format f = Format.R32G32B32A32_Float;
		Format f2 = Format.R8G8B8A8_UNorm;
		Format df = Format.D32_Float;
		long num = 0L;
		num += GpuTexture.EstimateVramUsage(width, height, f, 1, depth: false, df);
		num += GpuTexture.EstimateVramUsage(width, height, f, 1, depth: false, df);
		num += GpuTexture.EstimateVramUsage(width, height, f2, 1, depth: false, df);
		if (msaaSampleCount < 0)
		{
			msaaSampleCount = Renderer.MultiSampleCount.GetInt();
		}
		if (msaaSampleCount > 1)
		{
			num += GpuTexture.EstimateVramUsage(width, height, f, msaaSampleCount, depth: false, Format.Unknown, msonly: true);
		}
		return num;
	}

	public PostScene(SharpDX.Direct3D11.Device device, int width, int height, int ssaaSampleCount, int msaaSampleCount)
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
		Format f = Format.R32G32B32A32_Float;
		Format f2 = Format.R8G8B8A8_UNorm;
		Format df = Format.D32_Float;
		Primary = new GpuTexture(Device, Width, Height, f, 1, 0, depth: false, df);
		Secondary1 = new GpuTexture(Device, Width, Height, f, 1, 0, depth: false, df);
		Secondary2 = new GpuTexture(Device, Width, Height, f2, 1, 0, depth: false, df);
		SecondaryRTVs = new RenderTargetView[2] { Secondary1.RTV, Secondary2.RTV };
		VramUsage += Primary.VramUsage;
		VramUsage += Secondary1.VramUsage;
		VramUsage += Secondary2.VramUsage;
		if (MSAASampleCount > 1)
		{
			PrimaryMS = new GpuTexture(Device, Width, Height, f, MSAASampleCount, 0, depth: false, df, msonly: true);
			VramUsage += PrimaryMS.VramUsage;
		}
	}

	public void DisposeBuffers()
	{
		if (Primary != null)
		{
			Primary.Dispose();
			Primary = null;
		}
		if (PrimaryMS != null)
		{
			PrimaryMS.Dispose();
			PrimaryMS = null;
		}
		if (Secondary1 != null)
		{
			Secondary1.Dispose();
			Secondary1 = null;
		}
		if (Secondary2 != null)
		{
			Secondary2.Dispose();
			Secondary2 = null;
		}
		SecondaryRTVs = null;
		VramUsage = 0L;
	}

	public void ClearPrimary(DeviceContext context)
	{
		ColourF colour = new ColourF(0f, 0f, 0f, 0f);
		Primary.Clear(context, colour);
	}

	public void ClearPrimaryMS(DeviceContext context)
	{
		ColourF colour = new ColourF(0f, 0f, 0f, 0f);
		(PrimaryMS ?? Primary)?.Clear(context, colour);
	}

	public void ClearSecondary(DeviceContext context)
	{
		ColourF colour = new ColourF(0f, 0f, 0f, 0f);
		Secondary1.Clear(context, colour);
		Secondary2.Clear(context, colour);
	}

	public void ClearSecondary1(DeviceContext context)
	{
		ColourF colour = new ColourF(0f, 0f, 0f, 0f);
		Secondary1.Clear(context, colour);
	}

	public void SetPrimary(DeviceContext context)
	{
		Primary.SetRenderTarget(context);
		context.Rasterizer.SetViewport(Viewport);
	}

	public void SetPrimaryMSWithSceneDepthMS(DeviceContext context, RenderableSceneView view)
	{
		RenderTargetView renderTargetView = PrimaryMS?.MSRTV ?? Primary?.RTV;
		DepthStencilView depthStencilView = view.DeferredScene?.GBuffers?.DSV ?? view.HDRScene?.Primary?.MSDSV ?? view.HDRScene?.Primary?.DSV;
		context.OutputMerger.SetRenderTargets(depthStencilView, renderTargetView);
		context.Rasterizer.SetViewport(Viewport);
	}

	public void SetSecondary(DeviceContext context)
	{
		context.OutputMerger.SetRenderTargets(null, SecondaryRTVs);
		context.Rasterizer.SetViewport(Viewport);
	}

	public void SetSecondary1(DeviceContext context)
	{
		context.OutputMerger.SetRenderTargets(null, Secondary1.RTV);
		context.Rasterizer.SetViewport(Viewport);
	}

	public ShaderResourceView GetSceneColour(RenderableSceneView view)
	{
		if (view.DeferredScene != null)
		{
			return view.DeferredScene.SceneColour.SRV;
		}
		if (view.HDRScene != null)
		{
			return view.HDRScene.Primary.SRV;
		}
		return null;
	}

	public ShaderResourceView GetSceneDepth(RenderableSceneView view)
	{
		if (view.DeferredScene != null)
		{
			return view.DeferredScene.GBuffers.DepthSRV;
		}
		if (view.HDRScene != null)
		{
			return view.HDRScene.Primary.DepthSRV;
		}
		return null;
	}

	public int GetSceneDepthSampleCount(RenderableSceneView view)
	{
		if (view.DeferredScene != null)
		{
			return view.DeferredScene.MSAASampleCount;
		}
		if (view.HDRScene != null)
		{
			return view.HDRScene.SampleCount;
		}
		return 1;
	}

	public void SetSceneColour(DeviceContext context, RenderableSceneView view)
	{
		if (view.DeferredScene != null)
		{
			view.DeferredScene.SetSceneColour(context);
		}
		else if (view.HDRScene != null)
		{
			view.HDRScene.SetPrimary(context);
		}
	}

	public bool RenderPrimaryToSceneColour(DeviceContext context, RenderableSceneView view)
	{
		SetSceneColour(context, view);
		if (Renderer == null)
		{
			return false;
		}
		PostShader postShader = EnsureShader(Renderer);
		if (postShader == null)
		{
			return false;
		}
		Renderer.SetShaderState(context, in ShaderState.SolidNoDepth, force: true);
		CommonShaders commonShaders = Renderer.CommonShaders;
		RenderableMesh fullscreenQuad = Renderer.RenderShapes.FullscreenQuad;
		context.VertexShader.Set(commonShaders.EmptyVS.Shader);
		context.PixelShader.Set(postShader.BlendPS.Shader);
		context.PixelShader.SetShaderResource(0, Primary.SRV);
		context.InputAssembler.InputLayout = commonShaders.EmptyVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
		fullscreenQuad.Render(context);
		context.VertexShader.Set(null);
		context.PixelShader.Set(null);
		context.PixelShader.SetShaderResource(0, null);
		context.InputAssembler.InputLayout = null;
		return true;
	}

	public bool RenderPrimaryMSToSceneColour(DeviceContext context, RenderableSceneView view)
	{
		if (PrimaryMS == null)
		{
			return RenderPrimaryToSceneColour(context, view);
		}
		PrimaryMS.ResolveMS(context);
		SetSceneColour(context, view);
		if (Renderer == null)
		{
			return false;
		}
		PostShader postShader = EnsureShader(Renderer);
		if (postShader == null)
		{
			return false;
		}
		Renderer.SetShaderState(context, in ShaderState.SolidPremultAlphaNoDepth, force: true);
		PostShaderMSVars mSVars = postShader.MSVars;
		mSVars.SampleCount.Set((uint)MSAASampleCount);
		mSVars.SampleMult.Set(1f / (float)MSAASampleCount);
		mSVars.Update(context);
		CommonShaders commonShaders = Renderer.CommonShaders;
		RenderableMesh fullscreenQuad = Renderer.RenderShapes.FullscreenQuad;
		context.VertexShader.Set(commonShaders.EmptyVS.Shader);
		context.PixelShader.Set(postShader.BlendPSMS.Shader);
		context.PixelShader.SetConstantBuffer(0, mSVars.Buffer);
		context.PixelShader.SetShaderResource(0, PrimaryMS.MSSRV);
		context.InputAssembler.InputLayout = commonShaders.EmptyVS.GetInputLayout(Device, fullscreenQuad.VertexLayout);
		fullscreenQuad.Render(context);
		context.VertexShader.Set(null);
		context.PixelShader.Set(null);
		context.PixelShader.SetShaderResource(0, null);
		context.InputAssembler.InputLayout = null;
		return true;
	}

	public PostShader EnsureShader(Renderer renderer)
	{
		RenderableShader renderableShader = renderer.RenderableCache.GetRenderableShader(PostShader);
		if (renderableShader == null || !renderableShader.IsLoaded)
		{
			return null;
		}
		return renderableShader.Shader as PostShader;
	}
}
