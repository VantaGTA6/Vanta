using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class RenderableEntity : Renderable<Entity>
{
	public RenderableBatch Batch;

	public RenderableBatch BatchLod;

	public RenderableSkeleton Skeleton;

	public RenderableSkeleton[] SkeletonRigs;

	public RenderableLight[] Lights;

	public ShaderOverride ShaderOverride;

	public Matrix3x4[] AnimateUVW;

	public override void Init(Entity e)
	{
		Item = e;
		uint num = 0u;
		if (e.Batch != null)
		{
			Batch = new RenderableBatch();
			Batch.Init(e.Batch);
			num += (uint)(e.Batch.Data?.Length ?? 0);
		}
		if (e.BatchLod != null)
		{
			BatchLod = new RenderableBatch();
			BatchLod.Init(e.BatchLod);
			num += (uint)(e.BatchLod.Data?.Length ?? 0);
		}
		if (e.Skeleton != null)
		{
			Skeleton = new RenderableSkeleton();
			Skeleton.Init(e.Skeleton);
			num += Skeleton.TotalDataSize;
		}
		if (e.AnimateUVW != null)
		{
			AnimateUVW = new Matrix3x4[e.AnimateUVW.Length];
			Array.Copy(e.AnimateUVW, AnimateUVW, AnimateUVW.Length);
		}
		if (e.Lights != null)
		{
			int num2 = e.Lights.Length;
			Lights = new RenderableLight[num2];
			for (int i = 0; i < num2; i++)
			{
				RenderableLight renderableLight = new RenderableLight();
				renderableLight.Init(e.Lights[i]);
				Lights[i] = renderableLight;
			}
		}
		if (e.ShaderOverride != null)
		{
			ShaderOverride = e.ShaderOverride;
		}
		DataSize = num;
	}

	public override void Load(Device d)
	{
		Batch?.Load(d);
		BatchLod?.Load(d);
		Skeleton?.Load(d);
	}

	public override void Unload()
	{
		Batch?.Unload();
		BatchLod?.Unload();
		Skeleton?.Unload();
		if (SkeletonRigs != null)
		{
			for (int i = 0; i < SkeletonRigs.Length; i++)
			{
				SkeletonRigs[i].Unload();
			}
			SkeletonRigs = null;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void UpdateAnimateUVW()
	{
		Matrix3x4[] animateUVW = Item.AnimateUVW;
		if (animateUVW == null)
		{
			AnimateUVW = null;
			return;
		}
		if (AnimateUVW == null || animateUVW.Length != AnimateUVW.Length)
		{
			AnimateUVW = new Matrix3x4[animateUVW.Length];
		}
		Array.Copy(animateUVW, AnimateUVW, animateUVW.Length);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void UpdateLights(RenderableCache cache)
	{
		if (Lights != null)
		{
			for (int i = 0; i < Lights.Length; i++)
			{
				Lights[i].Update(cache);
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void UpdateBatch(DeviceContext context)
	{
		if (BatchLod != null)
		{
			EntityBatchLod batchLod = Item.BatchLod;
			EntityBatch entityBatch = batchLod?.Batch;
			if (entityBatch != null && batchLod.UpdateRequired && Monitor.TryEnter(entityBatch.SyncRoot))
			{
				BatchLod.Update(context);
				batchLod.UpdateRequired = false;
				Monitor.Exit(entityBatch.SyncRoot);
			}
		}
		else if (Batch != null)
		{
			EntityBatch batch = Item.Batch;
			if (batch != null && batch.UpdateRequired && Monitor.TryEnter(batch.SyncRoot))
			{
				Batch.Update(context);
				batch.UpdateRequired = false;
				Monitor.Exit(batch.SyncRoot);
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void UpdateSkeleton(Renderer renderer, RenderablePiece rp)
	{
		if (Skeleton == null)
		{
			return;
		}
		Skeleton.Update(renderer);
		if (rp?.AllRigs != null)
		{
			EnsureSkeletonRigs(rp, renderer.Device);
			for (int i = 0; i < SkeletonRigs.Length; i++)
			{
				SkeletonRigs[i].Update(renderer, Skeleton.Skeleton);
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void EnsureSkeletonRigs(RenderablePiece rp, Device device)
	{
		if (SkeletonRigs == null)
		{
			RenderableSkeleton[] allRigs = rp.AllRigs;
			RenderableSkeleton[] array = new RenderableSkeleton[allRigs.Length];
			for (int i = 0; i < allRigs.Length; i++)
			{
				RenderableSkeleton renderableSkeleton = new RenderableSkeleton();
				renderableSkeleton.Init(allRigs[i].Rig);
				renderableSkeleton.Load(device);
				renderableSkeleton.RigIndex = i;
				array[i] = renderableSkeleton;
			}
			SkeletonRigs = array;
		}
	}
}
