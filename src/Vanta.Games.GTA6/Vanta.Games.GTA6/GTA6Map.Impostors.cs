using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Games.GTA6.Integration.Map;

namespace Vanta.Games.GTA6;

// Distant trees and bushes as baked impostors (Gta6ImpostorBaker). The game's `<name>_imposter` prop
// batches give the positions (they coincide with the HD `<name>` batch instances); each impostor instance
// hides while its HD tree is in range and loaded, so the two never stack and forests do not end at the
// 220 m HD prop range.
public partial class GTA6Map
{
	public static Setting VegetationImpostorsSetting = Settings.Register("GTA6Map.VegetationImpostors", SettingType.Bool, true,
		"Draw baked impostors (two crossed cards) for trees and bushes beyond their HD range");

	public static Setting VegetationImpostorDistanceSetting = Settings.Register("GTA6Map.VegetationImpostorDistance", SettingType.Float, 1500f,
		"Metres up to which vegetation impostors are drawn (also limited by GTA6Map.MaxDrawDistance)");

	public static Setting ImpostorBakesPerUpdateSetting = Settings.Register("GTA6Map.ImpostorsPerUpdate", SettingType.Int, 16,
		"Impostors loaded per streaming pass, several at a time (from the disk cache, or rasterised from the tree model the first time)");

	private sealed class ImpostorBatch
	{
		public MapBatch Source;
		public string HdModelId;
		public string HdName;
		/// <summary>Distance inside which the HD batch of the same name draws its trees.</summary>
		public float HdLodDistance;
		public PropInstance[] Instances;
		public Matrix4x4[] Transforms;
		public Entity Entity;
		public Vector3 BuiltAt = new(float.NaN);
		public bool BuiltHdReady;
		public int Visible;
	}

	private readonly List<MapBatch> _impostorSources = new();
	private List<ImpostorBatch> _impostorBatches;

	internal static bool IsVegetationImpostorBatch(MapBatch b) =>
		b != null && b.Kind == "prop" && b.Count > 0 && !string.IsNullOrEmpty(b.ModelId)
		&& b.Name?.StartsWith("veg_", StringComparison.OrdinalIgnoreCase) == true
		&& b.Name.EndsWith("_imposter", StringComparison.OrdinalIgnoreCase);

	/// <summary>Pairs each imposter batch with an HD batch of the same base name (null when there is none).</summary>
	internal static List<(MapBatch Impostor, MapBatch Hd, float HdLodDistance)> PairImpostorBatches(IEnumerable<MapBatch> impostors, IEnumerable<MapBatch> hdBatches)
	{
		var byName = new Dictionary<string, (MapBatch Batch, float MinLod)>(StringComparer.OrdinalIgnoreCase);
		foreach (var hd in hdBatches)
		{
			if (hd?.Name == null || hd.Kind != "prop" || string.IsNullOrEmpty(hd.ModelId))
				continue;
			float lod = hd.LodDistance > 0f ? hd.LodDistance : 180f;
			byName[hd.Name] = byName.TryGetValue(hd.Name, out var known) ? (known.Batch, MathF.Min(known.MinLod, lod)) : (hd, lod);
		}
		var result = new List<(MapBatch, MapBatch, float)>();
		foreach (var imp in impostors)
		{
			string baseName = imp.Name.Substring(0, imp.Name.Length - "_imposter".Length);
			if (byName.TryGetValue(baseName, out var hd))
				result.Add((imp, hd.Batch, hd.MinLod));
		}
		return result;
	}

	private void InitImpostorBatches()
	{
		var batches = new List<ImpostorBatch>();
		foreach (var (imp, hd, hdLod) in PairImpostorBatches(_impostorSources, _propBatches ?? new List<MapBatch>()))
			batches.Add(new ImpostorBatch { Source = imp, HdModelId = hd.ModelId, HdName = hd.Name, HdLodDistance = hdLod });
		_impostorBatches = batches;
		_impostorSources.Clear();
	}

	/// <summary>Whether an impostor instance at <paramref name="distance"/> is drawn: outside the HD range
	/// (or inside it while the HD model is not loaded yet) and inside the impostor range.</summary>
	internal static bool ShowImpostorAt(float distance, float hdRange, bool hdReady, float impostorRange) =>
		distance <= impostorRange && (!hdReady || distance >= hdRange * 0.97f);

	private (int Batches, int Instances, int Baked) StreamImpostors(Vector3 camera, float maxDrawDistance, float hdPropRange)
	{
		if (!VegetationImpostorsSetting.GetBool() || _impostorBatches == null || _dump == null)
			return (0, 0, 0);
		float impostorRange = MathF.Min(maxDrawDistance, MathF.Max(0f, VegetationImpostorDistanceSetting.GetFloat()));
		int bakeBudget = Math.Clamp(ImpostorBakesPerUpdateSetting.GetInt(), 0, 64);
		int batchesDrawn = 0, instances = 0, baked = 0;
		// Nearest first, so the trees in view are baked before the far ones.
		_impostorOrder.Clear();
		for (int i = 0; i < _impostorBatches.Count; i++)
		{
			var b = _impostorBatches[i].Source;
			float d = Vector3.Distance(camera, Vector3.Clamp(camera, b.BoundsMin, b.BoundsMax));
			if (d <= impostorRange)
				_impostorOrder.Add((i, d));
		}
		_impostorOrder.Sort((a, b) => a.Distance.CompareTo(b.Distance));
		if (bakeBudget > 0)
		{
			var next = new List<(string, string)>();
			foreach (var (index, _) in _impostorOrder)
			{
				var batch = _impostorBatches[index];
				if (Cache.TryGetImpostor(batch.HdModelId, out _) || Cache.IsImpostorFailed(batch.HdModelId) || next.Exists(n => n.Item1 == batch.HdModelId))
					continue;
				if (next.Count == bakeBudget)
				{
					StreamUpdateRequest = true;
					break;
				}
				next.Add((batch.HdModelId, batch.HdName));
			}
			baked = Cache.LoadImpostors(next);
		}
		foreach (var (index, _) in _impostorOrder)
		{
			var batch = _impostorBatches[index];
			if (Cache.IsImpostorFailed(batch.HdModelId))
				continue;
			if (!Cache.TryGetImpostor(batch.HdModelId, out var piece))
				continue; // its turn comes in a later pass
			if (batch.Instances == null)
			{
				try { batch.Instances = _dump.ReadProps(batch.Source); }
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { batch.Instances = Array.Empty<PropInstance>(); }
				batch.Transforms = new Matrix4x4[batch.Instances.Length];
				for (int i = 0; i < batch.Instances.Length; i++)
					batch.Transforms[i] = InstanceTransform(batch.Instances[i]);
			}
			float hdRange = MathF.Min(batch.HdLodDistance, hdPropRange);
			bool hdReady = Cache.TryGetCachedPiece(batch.HdModelId, out _);
			bool rebuild = (batch.Entity == null && float.IsNaN(batch.BuiltAt.X)) || (batch.Entity != null && batch.Entity.Piece != piece) || batch.BuiltHdReady != hdReady
				|| !(Vector3.DistanceSquared(batch.BuiltAt, camera) < 12f * 12f);
			if (rebuild)
				RebuildImpostorEntity(batch, piece, camera, hdRange, hdReady, impostorRange);
			if (batch.Entity == null || batch.Visible == 0)
				continue;
			batch.Entity.StreamingDistance = Vector3.Distance(camera, Vector3.Clamp(camera, batch.Source.BoundsMin, batch.Source.BoundsMax));
			batch.Entity.LodDistMax = impostorRange + 50f;
			StreamEntities.Add(batch.Entity);
			batchesDrawn++;
			instances += batch.Visible;
		}
		return (batchesDrawn, instances, baked);
	}

	private readonly List<(int Index, float Distance)> _impostorOrder = new();

	/// <summary>Forgets the instances and entities of prop batches that left the loaded area.</summary>
	private void DropFarBatches(float range)
	{
		foreach (int bi in _batchPropsCache.Keys)
		{
			var b = _propBatches[bi];
			if (Vector3.Distance(StreamPosition, Vector3.Clamp(StreamPosition, b.BoundsMin, b.BoundsMax)) > range)
			{
				_batchPropsCache.Remove(bi);
				if (_batchEntities.Remove(bi, out var gone))
					foreach (var e in gone)
						if (e != null) _batchEntityCount--;
			}
			else if (_batchEntities.TryGetValue(bi, out var made))
				for (int i = 0; i < made.Length; i++)
					if (made[i] != null && Vector3.Distance(StreamPosition, made[i].Position) > range)
					{
						made[i] = null;
						_batchEntityCount--;
					}
		}
	}

	private static Matrix4x4 InstanceTransform(PropInstance inst)
	{
		Quaternion q = inst.Rotation.LengthSquared() > 1e-6f ? Quaternion.Normalize(inst.Rotation) : Quaternion.Identity;
		// Impostors stay upright: keep only the instance's yaw (leaning HD trees still read the same at range).
		var forward = Vector3.Transform(Vector3.UnitX, q);
		float yaw = MathF.Atan2(forward.Y, forward.X);
		float s = float.IsFinite(inst.Scale.Z) && inst.Scale.Z > 0.05f && inst.Scale.Z < 10f ? inst.Scale.Z : 1f;
		return Matrix4x4.CreateScale(s) * Matrix4x4.CreateRotationZ(yaw) * Matrix4x4.CreateTranslation(inst.Position);
	}

	private void RebuildImpostorEntity(ImpostorBatch batch, Piece piece, Vector3 camera, float hdRange, bool hdReady, float impostorRange)
	{
		batch.BuiltAt = camera;
		batch.BuiltHdReady = hdReady;
		var kept = new List<Matrix4x4>(batch.Transforms.Length);
		var min = new Vector3(float.MaxValue);
		var max = new Vector3(float.MinValue);
		for (int i = 0; i < batch.Transforms.Length; i++)
		{
			var p = batch.Instances[i].Position;
			if (!float.IsFinite(p.X + p.Y + p.Z))
				continue;
			if (!ShowImpostorAt(Vector3.Distance(camera, p), hdRange, hdReady, impostorRange))
				continue;
			kept.Add(batch.Transforms[i]);
			min = Vector3.Min(min, p);
			max = Vector3.Max(max, p);
		}
		batch.Visible = kept.Count;
		if (kept.Count == 0)
		{
			batch.Entity = null;
			return;
		}
		var data = new byte[kept.Count * 64];
		var span = MemoryMarshal.Cast<byte, EntityBatchInstance1>(data.AsSpan());
		for (int i = 0; i < kept.Count; i++)
		{
			var inst = default(EntityBatchInstance1);
			var m = kept[i];
			inst.SetTransform(in m);
			span[i] = inst;
		}
		float radius = Vector3.Max(Vector3.Abs(piece.BoundingBox.Minimum), Vector3.Abs(piece.BoundingBox.Maximum)).Length() * 3f;
		var bounds = new BoundingBox(min - new Vector3(radius), max + new Vector3(radius));
		// A batch's GPU buffer is sized once, so a new instance set always gets a new entity (as grass does).
		var entity = new Entity(piece, Vector3.Zero, Quaternion.Identity, Vector3.One)
		{
			Name = batch.Source.Name,
			Level = this,
			EditorLocked = true,
			StreamAutoCleanup = false,
			DisablePhysics = true,
			DisableMouseSelect = true,
			RenderInEnvmapView = false,
			RenderInShadowView = false,
		};
		entity.Batch = new EntityBatch(entity, kept.Count, 1, new Vector4(bounds.Minimum, 0f), new Vector4(bounds.Size, 1f),
			new Vector4(1f, 1f, 0f, 0f)) { UseBoxForLodDistance = true };
		Buffer.BlockCopy(data, 0, entity.Batch.Data, 0, data.Length);
		entity.UpdateNeedsRenderable();
		batch.Entity = entity;
		var sphere = new BoundingSphere(bounds.Center, bounds.Size.Length() * 0.5f);
		batch.Entity.UpdateBounds(ref sphere, ref bounds);
	}
}
