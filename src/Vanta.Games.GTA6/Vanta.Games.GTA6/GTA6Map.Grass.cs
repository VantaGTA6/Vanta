using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Games.GTA6.Integration.Map;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Vanta.Games.GTA6.Integration.Tests")]

namespace Vanta.Games.GTA6;

public partial class GTA6Map
{
	private readonly List<MapBatch> _grassBatches = new();
	private readonly Dictionary<int, Entity> _grassEntities = new();
	private readonly HashSet<int> _failedGrassBatches = new();
	private readonly Dictionary<int, Entity> _grassFarEntities = new();

	public static Setting GrassSetting = Settings.Register("GTA6Map.Grass", SettingType.Bool, true, "Show the grass");

	public static Setting GrassFarDensitySetting = Settings.Register("GTA6Map.GrassFarDensity", SettingType.Float, 0.5f,
		"Share of grass instances kept in the far half of the grass range (1 = all, the old behaviour)");

	/// <summary>
	/// Deterministic, spatially scattered subset of a grass batch: instance <c>i</c> is kept when its
	/// hash falls below <paramref name="density"/>, so the thinned set is stable and evenly spread.
	/// </summary>
	internal static GrassInstance[] ThinGrass(GrassInstance[] instances, float density)
	{
		if (density >= 1f)
			return instances;
		uint threshold = (uint)(Math.Clamp(density, 0f, 1f) * 65536f);
		var kept = new List<GrassInstance>((int)(instances.Length * density) + 1);
		for (int i = 0; i < instances.Length; i++)
		{
			uint h = unchecked((uint)i * 2654435761u) >> 16;
			if (h < threshold)
				kept.Add(instances[i]);
		}
		return kept.ToArray();
	}

	internal static bool IsBatchProxy(string name) => name != null &&
		(name.Contains("_imposter", StringComparison.OrdinalIgnoreCase) ||
		 name.Contains("_batchlod", StringComparison.OrdinalIgnoreCase) ||
		 name.Contains("_batch_lod", StringComparison.OrdinalIgnoreCase) ||
		 name.Contains("_slod", StringComparison.OrdinalIgnoreCase));

	private static bool IsValidGrassBounds(MapBatch batch) =>
		float.IsFinite(batch.BoundsMin.LengthSquared()) && float.IsFinite(batch.BoundsMax.LengthSquared()) &&
		batch.BoundsMin.X <= batch.BoundsMax.X && batch.BoundsMin.Y <= batch.BoundsMax.Y && batch.BoundsMin.Z <= batch.BoundsMax.Z;

	internal static float GetGrassBatchRange(MapBatch batch, float maxDrawDistance)
	{
		const float detailRange = 45f;
		float sourceRange = float.IsFinite(batch.LodDistance) && batch.LodDistance > 0f
			? batch.LodDistance : detailRange;
		bool usesAuthoredRange = batch.Name?.StartsWith("veg_bush_", StringComparison.OrdinalIgnoreCase) == true
			|| batch.Name?.StartsWith("veg_tree_", StringComparison.OrdinalIgnoreCase) == true
			|| batch.Name?.StartsWith("veg_crop_", StringComparison.OrdinalIgnoreCase) == true;
		return MathF.Min(maxDrawDistance, usesAuthoredRange ? sourceRange : MathF.Min(detailRange, sourceRange));
	}

	private (int InRange, int Submitted, int Instances) StreamGrass(Vector3 camera, float maxDrawDistance)
	{
		int inRange = 0, submitted = 0, instances = 0;
		if (!GrassSetting.GetBool())
			return (0, 0, 0);
		for (int i = 0; i < _grassBatches.Count; i++)
		{
			var source = _grassBatches[i];
			float distance = Vector3.Distance(camera, Vector3.Clamp(camera, source.BoundsMin, source.BoundsMax));
			float range = GetGrassBatchRange(source, maxDrawDistance);
			if (distance > range)
			{
				if (distance > range + 20f)
				{
					_grassEntities.Remove(i);
					_grassFarEntities.Remove(i);
				}
				continue;
			}
			inRange++;
			if (_diagnosticHiddenPlacements.Count > 0 && _diagnosticHiddenPlacements.Contains($"grass:{i}"))
				continue;
			if (_failedGrassBatches.Contains(i))
				continue;
			if (!Cache.TryGetCachedPiece(source.ModelId, out var piece))
			{
				if (!Cache.IsKnown(source.ModelId))
				{
					var model = new MapEntity { ModelId = source.ModelId, Name = source.Name };
					_pendingLoads.Add(($"grass:{i}", model, distance, range, MapStreamer.GetLoadPriority(0, distance, 0f)));
				}
				continue;
			}
			// Far half of the range: a thinned copy of the batch (the LOD dissolve blends the switch).
			float farDensity = GrassFarDensitySetting.GetFloat();
			bool far = farDensity < 1f && distance > range * 0.5f;
			var entities = far ? _grassFarEntities : _grassEntities;
			if (!entities.TryGetValue(i, out var entity) || entity.Piece != piece)
			{
				try
				{
					var all = _dump.ReadGrass(source);
					var kept = far ? ThinGrass(all, farDensity) : all;
					if (kept.Length == 0)
						kept = all;
					entity = CreateGrassEntity(source, piece, kept);
				}
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
				{
					_failedGrassBatches.Add(i);
					Console.Write("GTA6Map", $"Grass batch {source.Map} at {source.First}: {ex.Message}");
					continue;
				}
				entity.Level = this;
				entities[i] = entity;
			}
			entity.StreamingDistance = distance;
			entity.LodDistMax = range;
			StreamEntities.Add(entity);
			submitted++;
			instances += entity.Batch.InstanceCount;
		}
		return (inRange, submitted, instances);
	}

	private object InspectGrassBatches(string filter, Vector3 camera, float maxDrawDistance)
	{
		if (string.IsNullOrWhiteSpace(filter))
			return Array.Empty<object>();

		return _grassBatches.Select((source, index) => (source, index))
			.Where(item => item.source.Name?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true ||
				item.source.ModelId.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
				item.source.Map?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true)
			.Select(item =>
			{
				var (source, index) = item;
				float distance = Vector3.Distance(camera, Vector3.Clamp(camera, source.BoundsMin, source.BoundsMax));
				float range = GetGrassBatchRange(source, maxDrawDistance);
				string key = $"grass:{index}";
				return new
				{
					Key = key, Hidden = _diagnosticHiddenPlacements.Contains(key),
					source.Name, source.ModelId, source.Map, source.First, source.Count,
					Distance = distance, Range = range, InRange = distance <= range,
					Submitted = (_grassEntities.TryGetValue(index, out var entity) && StreamEntities.CurrentSet.Contains(entity))
						|| (_grassFarEntities.TryGetValue(index, out var farEntity) && StreamEntities.CurrentSet.Contains(farEntity)),
					DecodeFailed = _failedGrassBatches.Contains(index) || Cache.IsFailed(source.ModelId),
				};
			})
			.OrderBy(item => item.Distance).Take(60).ToArray();
	}

	internal static Entity CreateGrassEntity(MapBatch source, Piece piece, GrassInstance[] instances)
	{
		var minimum = source.BoundsMin;
		var extent = Vector3.Max(source.BoundsMax - minimum, new Vector3(0.01f));
		float minScale = float.IsFinite(source.ScaleRange.X) && source.ScaleRange.X > 0f ? source.ScaleRange.X : 1f;
		float maxScale = float.IsFinite(source.ScaleRange.Y) ? MathF.Max(minScale, source.ScaleRange.Y) : minScale;
		var entity = new Entity(piece, Vector3.Zero, Quaternion.Identity, Vector3.One)
		{
			Name = source.Name ?? source.ModelId,
			EditorLocked = true,
			StreamAutoCleanup = false,
			DisablePhysics = true,
			RenderInEnvmapView = false
		};
		// Layout 2 is the renderer's packed foliage instance format. Positions are quantized within the world box.
		var batch = new EntityBatch(entity, instances.Length, 2, new Vector4(minimum, 0f), new Vector4(extent, 1f),
			new Vector4(minScale, maxScale, 0f, 0f)) { UseBoxForLodDistance = true };
		var data = MemoryMarshal.Cast<byte, EntityBatchInstance2>(batch.Data.AsSpan());
		for (int i = 0; i < instances.Length; i++)
		{
			var grass = instances[i];
			var offset = Vector3.Clamp((grass.Position - minimum) / extent, Vector3.Zero, Vector3.One);
			data[i] = new EntityBatchInstance2
			{
				PositionX = (ushort)MathF.Round(offset.X * ushort.MaxValue),
				PositionY = (ushort)MathF.Round(offset.Y * ushort.MaxValue),
				PositionZ = (ushort)MathF.Round(offset.Z * ushort.MaxValue),
				NormalX = (byte)MathF.Round(Math.Clamp(grass.Normal.X * 0.5f + 0.5f, 0f, 1f) * byte.MaxValue),
				NormalY = (byte)MathF.Round(Math.Clamp(grass.Normal.Y * 0.5f + 0.5f, 0f, 1f) * byte.MaxValue),
				ColourR = grass.Colour[0],
				ColourG = grass.Colour[1],
				ColourB = grass.Colour[2],
				Scale = grass.Scale,
				ParamX = grass.Ao
			};
		}
		entity.Batch = batch;
		entity.UpdateNeedsRenderable();
		// The farthest corner may mix components from opposite box extremes.
		// A pivot-centered radius must bound it under every instance rotation.
		float meshRadius = Vector3.Max(Vector3.Abs(piece.BoundingBox.Minimum), Vector3.Abs(piece.BoundingBox.Maximum)).Length();
		var padding = new Vector3(meshRadius * maxScale);
		var bounds = new BoundingBox(minimum - padding, minimum + extent + padding);
		var sphere = new BoundingSphere(bounds.Center, bounds.Size.Length() * 0.5f);
		entity.UpdateBounds(ref sphere, ref bounds);
		return entity;
	}
}
