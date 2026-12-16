using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class RenderableCache
{
	public Renderer Renderer;

	public double CurrentTime;

	public DateTime LastUpdate = DateTime.UtcNow;

	public DateTime LastUnload = DateTime.UtcNow;

	public int MaxItemsPerLoop = 1;

	public RenderableCacheLookup[] AllLookups;

	public RenderableCacheLookup<SceneView, RenderableSceneView> SceneViews;

	public RenderableCacheLookup<Shader, RenderableShader> Shaders;

	public RenderableCacheLookup<Piece, RenderablePiece> Pieces;

	public RenderableCacheLookup<Entity, RenderableEntity> Entities;

	public RenderableCacheLookup<Texture, RenderableTexture> Textures;

	public Dictionary<uint, SamplerState> Samplers;

	public static Setting CacheTime = Settings.Register("Render.CacheTime", SettingType.Float, 1f, requireRestart: true);

	public static Setting CacheUnloadTime = Settings.Register("Render.CacheUnloadTime", SettingType.Float, 0.1f);

	public static Setting SceneViewCacheSize = Settings.Register("Render.SceneViewCacheSize", SettingType.Long, 2147483648L, requireRestart: true);

	public static Setting ShaderCacheSize = Settings.Register("Render.ShaderCacheSize", SettingType.Long, 104857600L, requireRestart: true);

	public static Setting PieceCacheSize = Settings.Register("Render.PieceCacheSize", SettingType.Long, 1073741824L, requireRestart: true);

	public static Setting EntityCacheSize = Settings.Register("Render.EntityCacheSize", SettingType.Long, 104857600L, requireRestart: true);

	public static Setting TextureCacheSize = Settings.Register("Render.TextureCacheSize", SettingType.Long, 2147483648L, requireRestart: true);

	public Statistic GraphicsMemoryUseStat = Statistics.Register("RenderableCache.GraphicsMemoryUse", StatisticType.Memory);

	public Statistic ItemCountStat = Statistics.Register("RenderableCache.ItemCount", StatisticType.Counter);

	public Statistic QueueLengthStat = Statistics.Register("RenderableCache.QueueLength", StatisticType.Counter);

	public Statistic SceneViewCountStat = Statistics.Register("RenderableCache.SceneViewCount", StatisticType.Counter);

	public Statistic ShaderCountStat = Statistics.Register("RenderableCache.ShaderCount", StatisticType.Counter);

	public Statistic PieceCountStat = Statistics.Register("RenderableCache.PieceCount", StatisticType.Counter);

	public Statistic EntityCountStat = Statistics.Register("RenderableCache.EntityCount", StatisticType.Counter);

	public Statistic TextureCountStat = Statistics.Register("RenderableCache.TextureCount", StatisticType.Counter);

	private object UpdateSyncRoot = new object();

	private Device CurrentDevice;

	public RenderableCache(Renderer renderer)
	{
		Renderer = renderer;
		double time = CacheTime.GetFloat();
		SceneViews = new RenderableCacheLookup<SceneView, RenderableSceneView>(SceneViewCacheSize.GetLong(), time, renderer);
		Shaders = new RenderableCacheLookup<Shader, RenderableShader>(ShaderCacheSize.GetLong(), time, renderer);
		Pieces = new RenderableCacheLookup<Piece, RenderablePiece>(PieceCacheSize.GetLong(), time, renderer);
		Entities = new RenderableCacheLookup<Entity, RenderableEntity>(EntityCacheSize.GetLong(), time, renderer);
		Textures = new RenderableCacheLookup<Texture, RenderableTexture>(TextureCacheSize.GetLong(), time, renderer);
		Samplers = new Dictionary<uint, SamplerState>();
		AllLookups = new RenderableCacheLookup[5] { SceneViews, Shaders, Pieces, Entities, Textures };
	}

	public void OnDeviceCreated(Device device)
	{
		CurrentDevice = device;
	}

	public void OnDeviceDestroyed()
	{
		CurrentDevice = null;
		for (int i = 0; i < AllLookups.Length; i++)
		{
			AllLookups[i].Clear();
		}
		foreach (KeyValuePair<uint, SamplerState> sampler in Samplers)
		{
			sampler.Value.Dispose();
		}
		Samplers.Clear();
	}

	public bool ContentThreadProc()
	{
		if (CurrentDevice == null)
		{
			return false;
		}
		Monitor.Enter(UpdateSyncRoot);
		DateTime utcNow = DateTime.UtcNow;
		double totalSeconds = (utcNow - LastUpdate).TotalSeconds;
		bool flag = (utcNow - LastUnload).TotalSeconds > (double)CacheUnloadTime.GetFloat() && totalSeconds < 0.25;
		bool flag2 = false;
		long num = 0L;
		int num2 = 0;
		int num3 = 0;
		for (int i = 0; i < AllLookups.Length; i++)
		{
			RenderableCacheLookup renderableCacheLookup = AllLookups[i];
			int num4 = renderableCacheLookup.LoadProc(CurrentDevice, MaxItemsPerLoop);
			flag2 = flag2 || num4 >= MaxItemsPerLoop;
			if (flag)
			{
				renderableCacheLookup.UnloadProc();
			}
			num += renderableCacheLookup.CacheUse;
			num2 += renderableCacheLookup.CurrentLoadedCount;
			num3 += renderableCacheLookup.QueueLength;
		}
		GraphicsMemoryUseStat.SetBytes(num);
		ItemCountStat.SetCounter(num2);
		QueueLengthStat.SetCounter(num3);
		SceneViewCountStat.SetCounter(SceneViews.CurrentLoadedCount);
		ShaderCountStat.SetCounter(Shaders.CurrentLoadedCount);
		PieceCountStat.SetCounter(Pieces.CurrentLoadedCount);
		EntityCountStat.SetCounter(Entities.CurrentLoadedCount);
		TextureCountStat.SetCounter(Textures.CurrentLoadedCount);
		if (flag)
		{
			LastUnload = DateTime.UtcNow;
		}
		LastUpdate = DateTime.UtcNow;
		Monitor.Exit(UpdateSyncRoot);
		return flag2;
	}

	public void RenderThreadSync(float elapsed)
	{
		CurrentTime += elapsed;
		for (int i = 0; i < AllLookups.Length; i++)
		{
			AllLookups[i].RenderThreadSync(CurrentTime);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public RenderableSceneView GetRenderableSceneView(SceneView view)
	{
		return SceneViews.GetImmediate(view);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public RenderableShader GetRenderableShader(Shader shader)
	{
		return Shaders.GetImmediate(shader);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public RenderablePiece GetRenderablePiece(Piece piece)
	{
		if (piece == null)
		{
			return null;
		}
		if (!piece.ImmediateLoad)
		{
			return Pieces.Get(piece);
		}
		return Pieces.GetImmediate(piece);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public RenderableEntity GetRenderableEntity(Entity entity)
	{
		return Entities.GetImmediate(entity);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public RenderableTexture GetRenderableTexture(Texture texture)
	{
		RenderableTexture renderableTexture = (texture.ImmediateLoad ? Textures.GetImmediate(texture) : Textures.Get(texture));
		renderableTexture.Sampler = GetSamplerState(texture.Sampler);
		if (texture.SourceView != null)
		{
			renderableTexture.SourceView = GetRenderableSceneView(texture.SourceView);
			renderableTexture.ShaderResourceView = renderableTexture.SourceView?.GetTextureSRV();
			if (renderableTexture.SourceView != null && !renderableTexture.SourceView.RenderCompleted)
			{
				texture.SourceView.RenderCompleted = false;
			}
		}
		return renderableTexture;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public SamplerState GetSamplerState(in TextureSampler sampler)
	{
		if (Samplers.TryGetValue(sampler.Value, out var value))
		{
			return value;
		}
		Filter filter = Filter.MinMagMipPoint;
		int maximumAnisotropy = 1;
		switch (sampler.Filter)
		{
		default:
			filter = Filter.MinMagMipPoint;
			break;
		case TextureSamplerFilter.Linear:
			filter = Filter.MinMagMipLinear;
			break;
		case TextureSamplerFilter.Anisotropic:
			filter = Filter.Anisotropic;
			maximumAnisotropy = 8;
			break;
		}
		Device currentDevice = CurrentDevice;
		if (currentDevice == null || currentDevice.IsDisposed)
		{
			return null;
		}
		value = new SamplerState(currentDevice, new SamplerStateDescription
		{
			AddressU = sampler.ModeU,
			AddressV = sampler.ModeV,
			AddressW = sampler.ModeW,
			BorderColor = Colour.Black,
			ComparisonFunction = Comparison.Always,
			Filter = filter,
			MaximumAnisotropy = maximumAnisotropy,
			MaximumLod = float.MaxValue,
			MinimumLod = 0f,
			MipLodBias = 0f
		});
		Samplers[sampler.Value] = value;
		return value;
	}
}
