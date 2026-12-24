using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Vanta.Core.Engine;
using SharpDX.DXGI;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class RenderableSceneView : Renderable<SceneView>
{
	public RenderableSceneView CascadeRoot;

	public Shadowmap Shadowmap;

	public Shadowmap DefaultCSMShadowmap;

	public EnvironmentMap EnvironmentMap;

	public DeferredScene DeferredScene;

	public PostScene PostScene;

	public HDRScene HDRScene;

	public CubeMap CubeMap;

	public SceneViewParams Params;

	public List<RenderableSceneViewProjection> Projections = new List<RenderableSceneViewProjection>();

	public RenderableSceneViewProjection LocalProjection = new RenderableSceneViewProjection();

	public bool RenderCompleted;

	public double CurrentRealTime;

	public float CurrentElapsedTime;

	public SceneViewType Type => Params.Type;

	public SceneViewShading Shading => Params.Shading;

	public int Width => Params.Width;

	public int Height => Params.Height;

	public int SampleCount => Params.SampleCount;

	public int SampleQuality => Params.SampleQuality;

	public bool PostProcessing => Params.PostProcessing;

	public override void Init(SceneView v)
	{
		Item = v;
		Params = v.Params;
		LocalProjection.Params = v.LocalProjection.Params;
		long num = 0L;
		switch (Type)
		{
		case SceneViewType.ShadowMap:
			if (Item.ShadowView != null)
			{
				num += Item.ShadowView.EstimateVramUsage();
			}
			break;
		case SceneViewType.EnviroMap:
		case SceneViewType.Texture:
		case SceneViewType.CubeMap:
			if (Params.Cascade != 0)
			{
				break;
			}
			if (Shading == SceneViewShading.Deferred)
			{
				num += DeferredScene.EstimateVramUsage(Width, Height, 1, SampleCount);
			}
			if (Shading != SceneViewShading.LDR)
			{
				num += HDRScene.EstimateVramUsage(Width, Height, SampleCount, toneMappingEnable: false);
				if (PostProcessing)
				{
					num += PostScene.EstimateVramUsage(Width, Height, 1, SampleCount);
				}
			}
			if (Type == SceneViewType.CubeMap)
			{
				num += CubeMap.EstimateVramUsage(Width, Format.R32G32B32A32_Float);
			}
			break;
		}
		DataSize = num;
	}

	public override void Load(SharpDX.Direct3D11.Device d)
	{
		switch (Type)
		{
		case SceneViewType.ShadowMap:
			if (Item.ShadowView != null)
			{
				Shadowmap = Item.ShadowView.CreateShadowmap(d);
			}
			break;
		case SceneViewType.EnviroMap:
		case SceneViewType.Texture:
		case SceneViewType.CubeMap:
			if (Params.Cascade != 0)
			{
				break;
			}
			if (Shading == SceneViewShading.Deferred)
			{
				DeferredScene = new DeferredScene(d, Width, Height, 1, SampleCount);
			}
			if (Shading != SceneViewShading.LDR)
			{
				HDRScene = new HDRScene(d, Width, Height, SampleCount, SampleQuality, toneMappingEnable: false);
				if (PostProcessing)
				{
					PostScene = new PostScene(d, Width, Height, 1, SampleCount);
				}
			}
			if (Type == SceneViewType.CubeMap)
			{
				CubeMap = new CubeMap(d, Width, Format.R32G32B32A32_Float);
			}
			break;
		case SceneViewType.None:
		case SceneViewType.Screen:
		case SceneViewType.Overlay:
			break;
		}
	}

	public override void Unload()
	{
		switch (Type)
		{
		case SceneViewType.ShadowMap:
			Shadowmap?.Dispose();
			break;
		case SceneViewType.EnviroMap:
		case SceneViewType.Texture:
		case SceneViewType.CubeMap:
			if (Params.Cascade != 0)
			{
				break;
			}
			DeferredScene?.Dispose();
			if (Shading != SceneViewShading.LDR)
			{
				HDRScene?.Dispose();
				if (PostProcessing)
				{
					PostScene?.Dispose();
				}
			}
			if (Type == SceneViewType.CubeMap)
			{
				CubeMap?.Dispose();
			}
			break;
		}
		DeferredScene = null;
		PostScene = null;
		HDRScene = null;
		Shadowmap = null;
		CubeMap = null;
	}

	public void Update(RenderableSceneView cascadeRoot)
	{
		Scene scene = Item.Scene;
		if (scene != null)
		{
			CurrentRealTime = scene.CurrentRealTime;
			CurrentElapsedTime = scene.CurrentElapsedTime;
		}
		CascadeRoot = cascadeRoot;
		SceneViewType type = Type;
		if ((type == SceneViewType.EnviroMap || (uint)(type - 5) <= 1u) && Params.Cascade != 0)
		{
			DeferredScene = CascadeRoot.DeferredScene;
			HDRScene = CascadeRoot.HDRScene;
			PostScene = CascadeRoot.PostScene;
			CubeMap = CascadeRoot.CubeMap;
		}
		if (Type == SceneViewType.Texture && (Width != Item.Params.Width || Height != Item.Params.Height))
		{
			Renderer.RenderableCache.SceneViews.UpdateImmediate(this);
		}
		Params = Item.Params;
		LocalProjection.Params = Item.LocalProjection.Params;
		LocalProjection.Level = Item.LocalProjection.Level;
		LocalProjection.Clear();
		while (Projections.Count > Item.Projections.Count)
		{
			Projections.RemoveAt(Projections.Count - 1);
		}
		while (Projections.Count < Item.Projections.Count)
		{
			Projections.Add(new RenderableSceneViewProjection());
		}
		int count = Projections.Count;
		int num = count - 1;
		for (int i = 0; i < count; i++)
		{
			RenderableSceneViewProjection renderableSceneViewProjection = Projections[i];
			SceneViewProjection sceneViewProjection = (renderableSceneViewProjection.SceneProj = Item.Projections[num - i]);
			renderableSceneViewProjection.Params = sceneViewProjection.Params;
			renderableSceneViewProjection.Level = sceneViewProjection.Level;
			renderableSceneViewProjection.IsSubProjection = sceneViewProjection.IsSubProjection;
			renderableSceneViewProjection.Clear();
		}
		if (PostScene != null)
		{
			PostScene.Renderer = Renderer;
		}
		if (Params.Cascade == 0)
		{
			if (Type == SceneViewType.EnviroMap)
			{
				EnvironmentMap?.BeginFrame();
			}
			else if (Type == SceneViewType.CubeMap)
			{
				CubeMap?.BeginFrame();
			}
		}
	}

	public ShaderResourceView GetTextureSRV()
	{
		if (Type == SceneViewType.CubeMap)
		{
			return CubeMap?.PrimaryCube?.SRV;
		}
		return GetSceneColourSRV();
	}

	public ShaderResourceView GetSceneColourSRV()
	{
		switch (Type)
		{
		default:
			return null;
		case SceneViewType.Screen:
		case SceneViewType.EnviroMap:
		case SceneViewType.Texture:
		case SceneViewType.CubeMap:
			if (DeferredScene != null)
			{
				return DeferredScene.SceneColour.SRV;
			}
			if (HDRScene != null)
			{
				return HDRScene.Primary.SRV;
			}
			return null;
		}
	}

	public ShaderResourceView GetSceneDepthSRV()
	{
		switch (Type)
		{
		default:
			return null;
		case SceneViewType.Screen:
		case SceneViewType.EnviroMap:
		case SceneViewType.Texture:
		case SceneViewType.CubeMap:
			if (DeferredScene != null)
			{
				return DeferredScene.SceneDepth.SRV;
			}
			if (HDRScene != null)
			{
				return HDRScene.Primary.DepthSRV;
			}
			return null;
		}
	}

	public void SetPrimaryRenderTarget(DeviceContext context)
	{
		switch (Type)
		{
		case SceneViewType.ShadowMap:
			if (CascadeRoot?.Shadowmap != null)
			{
				CascadeRoot.Shadowmap.BeginDepthRender(context, Params.Cascade);
			}
			break;
		case SceneViewType.Screen:
		case SceneViewType.EnviroMap:
		case SceneViewType.Texture:
		case SceneViewType.CubeMap:
			if (DeferredScene != null)
			{
				DeferredScene.SetGBuffers(context);
			}
			else if (HDRScene != null)
			{
				HDRScene.SetPrimary(context);
			}
			break;
		case SceneViewType.None:
		case SceneViewType.Overlay:
			break;
		}
	}

	public void ClearRenderTargets(DeviceContext context)
	{
		if (Type == SceneViewType.ShadowMap)
		{
			if (Shadowmap != null)
			{
				Shadowmap.Clear(context);
			}
			return;
		}
		if (HDRScene != null)
		{
			HDRScene.Clear(context);
			HDRScene.ClearDepth(context);
		}
		if (PostScene != null)
		{
			PostScene.ClearPrimary(context);
		}
		if (DeferredScene != null)
		{
			DeferredScene.Clear(context);
			DeferredScene.ClearDepth(context);
		}
	}

	public void RenderComplete(DeviceContext context, bool ok)
	{
		if (Type == SceneViewType.EnviroMap)
		{
			CascadeRoot?.EnvironmentMap?.CubeMapFaceCompleted(Renderer, context, this);
		}
		else if (Type == SceneViewType.CubeMap)
		{
			CascadeRoot?.CubeMap?.CubeMapFaceCompleted(Renderer, context, this);
		}
		RenderCompleted |= ok;
		Item.RenderCompleted |= ok;
		Item.LastRenderWhole = ok;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public RenderableSceneViewProjection GetProjection(int index)
	{
		if (index >= Projections.Count)
		{
			return null;
		}
		return Projections[index];
	}

	public override string ToString()
	{
		return Params.Order + ": " + Type;
	}
}
