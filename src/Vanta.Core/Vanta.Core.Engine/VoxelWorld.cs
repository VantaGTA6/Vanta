using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class VoxelWorld : Level
{
	public static readonly int ChunkSize = 32;

	public static readonly int ChunkVoxelDim = ChunkSize + 3;

	public static readonly int ChunkVoxelDim2 = ChunkVoxelDim * ChunkVoxelDim;

	public static readonly int ChunkVoxelDim3 = ChunkVoxelDim * ChunkVoxelDim * ChunkVoxelDim;

	public float VoxelSize = 1f;

	public double VoxelSizeInv = 1.0;

	public Vector4I RootChunkID;

	public VoxelBox WorldSize;

	public VoxelGenerator Generator;

	public SimpleCache<Vector4I, VoxelWorldChunk> ChunkCache = new SimpleCache<Vector4I, VoxelWorldChunk>();

	public SimpleCache<Vector4I, VoxelWorldChunk> PhysicsChunks = new SimpleCache<Vector4I, VoxelWorldChunk>();

	public SimpleCache<Vector4I, VoxelWorldChunk> VisibleChunks = new SimpleCache<Vector4I, VoxelWorldChunk>();

	public Dictionary<Vector4I, VoxelWorldChunk> EditedChunks = new Dictionary<Vector4I, VoxelWorldChunk>();

	public Dictionary<Vector4I, VoxelBox> LodEditBoxes = new Dictionary<Vector4I, VoxelBox>();

	public VoxelBox[] StreamBoxes;

	public Vector3D StreamPos;

	public Player StreamPlayer;

	public float StreamDetail = 2f;

	public Level TargetLevel;

	public Vector3D TargetOrigin;

	public HashSet<VoxelWorldChunk> MainVisChunks = new HashSet<VoxelWorldChunk>();

	public HashSet<VoxelWorldChunk> MainPhysChunks = new HashSet<VoxelWorldChunk>();

	private ConcurrentQueue<VoxelWorldEdit> EditQueue = new ConcurrentQueue<VoxelWorldEdit>();

	private ConcurrentQueue<VoxelWorldChunkUpdate[]> UpdateQueue = new ConcurrentQueue<VoxelWorldChunkUpdate[]>();

	private List<VoxelWorldChunkUpdate> UpdateList = new List<VoxelWorldChunkUpdate>();

	private HashSet<VoxelWorldChunk> GenChunksSet = new HashSet<VoxelWorldChunk>();

	private List<VoxelWorldChunk> ProcessChunks = new List<VoxelWorldChunk>();

	private List<VoxelWorldChunk> UpdateVChunks = new List<VoxelWorldChunk>();

	private List<VoxelWorldChunk> UpdatePChunks = new List<VoxelWorldChunk>();

	private List<VoxelWorldLodStitch> LodStitches = new List<VoxelWorldLodStitch>();

	private VoxelWorldLodStitcher LodStitcherActive;

	private VoxelWorldEdit ProcessEdit;

	private VoxelBox ProcessBox;

	protected ParallelOptions ParallelOptions = new ParallelOptions
	{
		MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount - 4)
	};

	protected bool EnableMultithreading = true;

	public VoxelWorld(VoxelGenerator generator = null)
	{
		Name = "VoxelWorld";
		Generator = generator;
		if (generator != null)
		{
			generator.VoxelWorld = this;
			generator.GetSize(out var min, out var max, out var voxelSize);
			SetVoxelSize(voxelSize);
			EnsureWorldSize(GetMinVoxel(in min), GetMaxVoxel(in max));
		}
	}

	public void SetVoxelSize(float size)
	{
		VoxelSize = size;
		VoxelSizeInv = 1.0 / (double)size;
	}

	public override void Update(float elapsed)
	{
		base.Update(elapsed);
		VoxelWorldChunkUpdate[] result;
		while (UpdateQueue.TryDequeue(out result))
		{
			VoxelWorldChunkUpdate[] array = result;
			for (int i = 0; i < array.Length; i++)
			{
				VoxelWorldChunkUpdate voxelWorldChunkUpdate = array[i];
				VoxelWorldChunk chunk = voxelWorldChunkUpdate.Chunk;
				switch (voxelWorldChunkUpdate.Type)
				{
				case VoxelWorldChunkUpdateType.UpdateVis:
					RemoveChunkFromLevel(chunk, physics: false);
					AddChunkToLevel(chunk, voxelWorldChunkUpdate.Entity, physics: false);
					break;
				case VoxelWorldChunkUpdateType.RemoveVis:
					MainVisChunks.Remove(chunk);
					RemoveChunkFromLevel(chunk, physics: false);
					break;
				case VoxelWorldChunkUpdateType.AddVis:
					MainVisChunks.Add(chunk);
					AddChunkToLevel(chunk, voxelWorldChunkUpdate.Entity, physics: false);
					break;
				case VoxelWorldChunkUpdateType.UpdatePhys:
					RemoveChunkFromLevel(chunk, physics: true);
					AddChunkToLevel(chunk, voxelWorldChunkUpdate.Entity, physics: true);
					break;
				case VoxelWorldChunkUpdateType.RemovePhys:
					MainPhysChunks.Remove(chunk);
					RemoveChunkFromLevel(chunk, physics: true);
					break;
				case VoxelWorldChunkUpdateType.AddPhys:
					MainPhysChunks.Add(chunk);
					AddChunkToLevel(chunk, voxelWorldChunkUpdate.Entity, physics: true);
					break;
				case VoxelWorldChunkUpdateType.Stitcher:
					if (LodStitcherActive != null)
					{
						(TargetLevel ?? Level)?.Remove(LodStitcherActive);
						LodStitcherActive = null;
					}
					if (voxelWorldChunkUpdate.Entity is VoxelWorldLodStitcher lodStitcherActive)
					{
						(TargetLevel ?? Level)?.Add(LodStitcherActive, temp: true);
						LodStitcherActive = lodStitcherActive;
					}
					break;
				}
			}
		}
	}

	public override void ContentThreadProc()
	{
		ChunkCache.BeginFrame();
		PhysicsChunks.BeginFrame();
		VisibleChunks.BeginFrame();
		if (StreamPlayer != null)
		{
			StreamPos = new Vector3D(StreamPlayer.Position) + TargetOrigin;
		}
		VoxelWorldEdit result;
		while (EditQueue.TryDequeue(out result))
		{
			PerformEdit(in result);
		}
		Vector3D streamPos = StreamPos;
		Dictionary<Vector4I, VoxelWorldChunk> current = VisibleChunks.Current;
		Dictionary<Vector4I, VoxelWorldChunk> current2 = PhysicsChunks.Current;
		GetVisibleChunks(in streamPos, current, current2);
		VoxelBox[] streamBoxes = StreamBoxes;
		if (streamBoxes != null)
		{
			VoxelBox[] array = streamBoxes;
			for (int i = 0; i < array.Length; i++)
			{
				_ = ref array[i];
			}
		}
		ProcessChunks.Clear();
		UpdateVChunks.Clear();
		UpdatePChunks.Clear();
		GenChunksSet.Clear();
		foreach (KeyValuePair<Vector4I, VoxelWorldChunk> item in current)
		{
			GenChunksSet.Add(item.Value);
		}
		foreach (KeyValuePair<Vector4I, VoxelWorldChunk> item2 in current2)
		{
			GenChunksSet.Add(item2.Value);
		}
		foreach (VoxelWorldChunk item3 in GenChunksSet)
		{
			if (!item3.IsEmpty && (item3.Mesh == null || item3.IsInvalidated))
			{
				ProcessChunks.Add(item3);
			}
		}
		GenChunksSet.Clear();
		if (ProcessChunks.Count > 0)
		{
			if (EnableMultithreading)
			{
				Parallel.For(0, ProcessChunks.Count, ParallelOptions, GenerateChunkProcess);
			}
			else
			{
				for (int j = 0; j < ProcessChunks.Count; j++)
				{
					GenerateChunkProcess(j);
				}
			}
			foreach (VoxelWorldChunk processChunk in ProcessChunks)
			{
				if (processChunk.IsEmpty)
				{
					current.Remove(processChunk.ID);
					if (processChunk.Box.LOD == 0)
					{
						current2.Remove(processChunk.ID);
					}
				}
				else
				{
					UpdateVChunks.Add(processChunk);
					if (processChunk.Box.LOD == 0)
					{
						UpdatePChunks.Add(processChunk);
					}
				}
			}
		}
		ProcessChunks.Clear();
		LodStitches.Clear();
		foreach (KeyValuePair<Vector4I, VoxelWorldChunk> item4 in current)
		{
			VoxelWorldChunk value = item4.Value;
			if (value != null)
			{
				Vector4I id = item4.Key;
				Vector3 zero = Vector3.Zero;
				Vector3 zero2 = Vector3.Zero;
				zero.X = CalcChunkEdgeFactor(in id, new Vector3I(1, 0, 0), current);
				zero.Y = CalcChunkEdgeFactor(in id, new Vector3I(0, 1, 0), current);
				zero.Z = CalcChunkEdgeFactor(in id, new Vector3I(0, 0, 1), current);
				zero2.X = CalcChunkEdgeFactor(in id, new Vector3I(-1, 0, 0), current);
				zero2.Y = CalcChunkEdgeFactor(in id, new Vector3I(0, -1, 0), current);
				zero2.Z = CalcChunkEdgeFactor(in id, new Vector3I(0, 0, -1), current);
				if (zero != value.EdgeFactorsP || zero2 != value.EdgeFactorsN)
				{
					value.EdgeFactorsP = zero;
					value.EdgeFactorsN = zero2;
					LodStitches.Add(new VoxelWorldLodStitch
					{
						Chunk = value,
						EdgeFactorsP = zero,
						EdgeFactorsN = zero2
					});
				}
			}
		}
		VoxelWorldLodStitcher voxelWorldLodStitcher = ((LodStitches.Count > 0) ? new VoxelWorldLodStitcher(LodStitches.ToArray()) : null);
		VisibleChunks.UpdateAddedRemoved();
		PhysicsChunks.UpdateAddedRemoved();
		if ((TargetLevel ?? Level) is StreamingLevelBase streamingLevelBase)
		{
			StreamChunkUpdates(UpdatePChunks, VoxelWorldChunkUpdateType.UpdatePhys, streamingLevelBase);
			StreamChunkUpdates(UpdateVChunks, VoxelWorldChunkUpdateType.UpdateVis, streamingLevelBase);
			StreamChunkUpdates(PhysicsChunks.Removed, VoxelWorldChunkUpdateType.RemovePhys, streamingLevelBase);
			StreamChunkUpdates(VisibleChunks.Removed, VoxelWorldChunkUpdateType.RemoveVis, streamingLevelBase);
			StreamChunkUpdates(PhysicsChunks.Added, VoxelWorldChunkUpdateType.AddPhys, streamingLevelBase);
			StreamChunkUpdates(VisibleChunks.Added, VoxelWorldChunkUpdateType.AddVis, streamingLevelBase);
			if (LodStitcherActive != null)
			{
				streamingLevelBase.RemoveStreamExtra(LodStitcherActive);
				LodStitcherActive = null;
			}
			if (voxelWorldLodStitcher != null)
			{
				streamingLevelBase.AddStreamExtra(voxelWorldLodStitcher);
				LodStitcherActive = voxelWorldLodStitcher;
			}
		}
		else
		{
			UpdateList.Clear();
			EnqueueChunkUpdates(UpdatePChunks, VoxelWorldChunkUpdateType.UpdatePhys);
			EnqueueChunkUpdates(UpdateVChunks, VoxelWorldChunkUpdateType.UpdateVis);
			EnqueueChunkUpdates(PhysicsChunks.Removed, VoxelWorldChunkUpdateType.RemovePhys);
			EnqueueChunkUpdates(VisibleChunks.Removed, VoxelWorldChunkUpdateType.RemoveVis);
			EnqueueChunkUpdates(PhysicsChunks.Added, VoxelWorldChunkUpdateType.AddPhys);
			EnqueueChunkUpdates(VisibleChunks.Added, VoxelWorldChunkUpdateType.AddVis);
			if (UpdateList.Count > 0)
			{
				UpdateList.Add(new VoxelWorldChunkUpdate
				{
					Type = VoxelWorldChunkUpdateType.Stitcher,
					Entity = voxelWorldLodStitcher
				});
				UpdateQueue.Enqueue(UpdateList.ToArray());
			}
			UpdateList.Clear();
		}
		VisibleChunks.ClearAddedRemoved();
		PhysicsChunks.ClearAddedRemoved();
		UpdatePChunks.Clear();
		UpdateVChunks.Clear();
		LodStitches.Clear();
	}

	public void GetVisibleChunks(in Vector3D streamPos, Dictionary<Vector4I, VoxelWorldChunk> vischunks, Dictionary<Vector4I, VoxelWorldChunk> physchunks)
	{
		for (int i = 0; i < 2; i++)
		{
			for (int j = 0; j < 2; j++)
			{
				for (int k = 0; k < 2; k++)
				{
					GetVisibleChunks(in streamPos, vischunks, physchunks, RootChunkID + new Vector4I(i, j, k, 0));
				}
			}
		}
	}

	private void GetVisibleChunks(in Vector3D streamPos, Dictionary<Vector4I, VoxelWorldChunk> vischunks, Dictionary<Vector4I, VoxelWorldChunk> physchunks, Vector4I id)
	{
		if (id.W <= 0)
		{
			VoxelWorldChunk voxelWorldChunk = EnsureChunk(in id);
			if (!voxelWorldChunk.IsEmpty)
			{
				vischunks[voxelWorldChunk.ID] = voxelWorldChunk;
				physchunks[voxelWorldChunk.ID] = voxelWorldChunk;
			}
			return;
		}
		float num = (float)(GetChunkCenter(in id) - streamPos).Length();
		float num2 = (float)((1 << id.W) * ChunkSize) * VoxelSize;
		if (num / num2 > StreamDetail)
		{
			VoxelWorldChunk voxelWorldChunk2 = EnsureChunk(in id);
			if (!voxelWorldChunk2.IsEmpty)
			{
				vischunks[voxelWorldChunk2.ID] = voxelWorldChunk2;
			}
			return;
		}
		Vector4I a = GetChildChunkID(in id);
		for (int i = 0; i < 2; i++)
		{
			for (int j = 0; j < 2; j++)
			{
				for (int k = 0; k < 2; k++)
				{
					GetVisibleChunks(in streamPos, vischunks, physchunks, a + new Vector4I(i, j, k, 0));
				}
			}
		}
	}

	public void EnqueueEdit(in VoxelWorldEdit e)
	{
		EditQueue.Enqueue(e);
	}

	private void PerformEdit(in VoxelWorldEdit e)
	{
		int num = 3;
		Vector3D a = e.Position + TargetOrigin;
		Vector3D pos = a - (double)e.Radius;
		Vector3D pos2 = a + (double)e.Radius;
		Vector3I a2 = GetMinVoxel(in pos);
		Vector3I a3 = GetMaxVoxel(in pos2);
		Vector3I min = a2 - num;
		Vector3I max = a3 + num;
		EnsureWorldSize(in min, in max);
		Vector4I chunkID = GetChunkID(in min, 0);
		Vector4I chunkID2 = GetChunkID(in max, 0);
		ProcessChunks.Clear();
		for (int i = chunkID.X; i <= chunkID2.X; i++)
		{
			for (int j = chunkID.Y; j <= chunkID2.Y; j++)
			{
				for (int k = chunkID.Z; k <= chunkID2.Z; k++)
				{
					VoxelWorldChunk voxelWorldChunk = EnsureEditedChunk(new Vector4I(i, j, k, 0));
					if (voxelWorldChunk != null)
					{
						ProcessChunks.Add(voxelWorldChunk);
					}
				}
			}
		}
		if (ProcessChunks.Count > 0)
		{
			ProcessEdit = e;
			ProcessBox.Min = a2;
			ProcessBox.Max = a3;
			if (EnableMultithreading)
			{
				Parallel.For(0, ProcessChunks.Count, ParallelOptions, ApplyEditProcess);
			}
			else
			{
				for (int l = 0; l < ProcessChunks.Count; l++)
				{
					ApplyEditProcess(l);
				}
			}
		}
		for (int m = 0; m < ProcessChunks.Count; m++)
		{
			VoxelWorldChunk voxelWorldChunk2 = ProcessChunks[m];
			VoxelBox box = voxelWorldChunk2.Box;
			Vector4I key = GetParentChunkID(in voxelWorldChunk2.ID);
			for (int n = key.W; n <= WorldSize.LOD; n++)
			{
				if (ChunkCache.TryGet(in key, out var val))
				{
					val.IsInvalidated = true;
					val.IsEmpty = false;
				}
				if (LodEditBoxes.TryGetValue(key, out var value))
				{
					value.Min = Vector3I.Min(in value.Min, in box.Min);
					value.Max = Vector3I.Max(in value.Max, in box.Max);
					LodEditBoxes[key] = value;
				}
				else
				{
					LodEditBoxes[key] = box;
				}
				key = GetParentChunkID(in key);
			}
		}
		ProcessChunks.Clear();
	}

	private void ApplyEditProcess(int it)
	{
		VoxelWorldChunk voxelWorldChunk = ProcessChunks[it];
		VoxelWorldEdit processEdit = ProcessEdit;
		Vector3I a = ProcessBox.Min;
		Vector3I a2 = ProcessBox.Max;
		float[] array = EnsureChunkValues(voxelWorldChunk, forceCreate: true);
		VoxelBox box = voxelWorldChunk.Box;
		VoxelWorldEditType type = processEdit.Type;
		VoxelWorldEditFlags flags = processEdit.Flags;
		bool flag = (flags & VoxelWorldEditFlags.Values) != 0;
		bool flag2 = (flags & VoxelWorldEditFlags.Colour) != 0;
		float amount = processEdit.Amount;
		float radius = processEdit.Radius;
		float num = VoxelSize / radius;
		float falloff = processEdit.Falloff;
		Vector3D b = (processEdit.Position + TargetOrigin) * VoxelSizeInv;
		Vector3I vector3I = Vector3I.Max(in a, in box.Min) - box.Min;
		Vector3I vector3I2 = Vector3I.Min(in a2, in box.Max) - box.Min;
		Vector3I min = box.Min;
		bool flag3 = false;
		for (int i = vector3I.X; i <= vector3I2.X; i++)
		{
			for (int j = vector3I.Y; j <= vector3I2.Y; j++)
			{
				for (int k = vector3I.Z; k <= vector3I2.Z; k++)
				{
					int num2 = i + j * ChunkVoxelDim + k * ChunkVoxelDim2;
					float num3 = (new Vector3D(i + min.X, j + min.Y, k + min.Z) - b).ToVector3().Length();
					float num4 = 1f - MathF.Pow(FloatUtil.Saturate(num3 * num), falloff);
					if (!(num4 <= 0f) && flag)
					{
						float num5 = array[num2];
						if (type == VoxelWorldEditType.Sculpt)
						{
							num5 += amount * num4;
						}
						array[num2] = num5;
						flag3 = true;
					}
				}
			}
		}
		if (flag3)
		{
			voxelWorldChunk.IsEmpty = false;
			voxelWorldChunk.IsEdited = true;
			voxelWorldChunk.IsInvalidated = true;
		}
	}

	private void GenerateChunkProcess(int it)
	{
		VoxelWorldChunk voxelWorldChunk = ProcessChunks[it];
		EnsureChunkValues(voxelWorldChunk);
		voxelWorldChunk.IsInvalidated = false;
		if (voxelWorldChunk.IsEmpty)
		{
			voxelWorldChunk.Mesh = null;
			return;
		}
		voxelWorldChunk.Mesh = VoxelMesh.CreateSurfaceNet(this, voxelWorldChunk);
		if (voxelWorldChunk.Mesh == null)
		{
			voxelWorldChunk.IsEmpty = true;
		}
		voxelWorldChunk.VisEntityUpdate = CreateChunkEntity(voxelWorldChunk, physics: false);
		if (voxelWorldChunk.ID.W <= 0)
		{
			voxelWorldChunk.PhysEntityUpdate = CreateChunkEntity(voxelWorldChunk, physics: true);
		}
		if (!voxelWorldChunk.IsEdited)
		{
			voxelWorldChunk.Values = null;
		}
	}

	protected virtual void EnsureWorldSize(in Vector3I min, in Vector3I max)
	{
		bool flag = WorldSize.Min == WorldSize.Max;
		Vector3I b = (flag ? min : Vector3I.Min(in WorldSize.Min, in min));
		Vector3I b2 = (flag ? max : Vector3I.Max(in WorldSize.Max, in max));
		if (WorldSize.Min != b || WorldSize.Max != b2)
		{
			WorldSize.Min = b;
			WorldSize.Max = b2;
			EnsureWorldRootChunkID();
		}
	}

	protected virtual void EnsureWorldRootChunkID()
	{
		int num = 0;
		Vector4I b = GetChunkID(in WorldSize.Min, num);
		Vector4I vector4I = GetChunkID(in WorldSize.Max, num) - b;
		while (vector4I.X > 1 || vector4I.Y > 1 || vector4I.Z > 1)
		{
			num++;
			b = GetChunkID(in WorldSize.Min, num);
			vector4I = GetChunkID(in WorldSize.Max, num) - b;
		}
		if (WorldSize.LOD != num && LodEditBoxes.Count > 0)
		{
			Dictionary<Vector4I, VoxelBox> dictionary = new Dictionary<Vector4I, VoxelBox>();
			for (int i = WorldSize.LOD; i < num; i++)
			{
				dictionary.Clear();
				foreach (KeyValuePair<Vector4I, VoxelBox> lodEditBox in LodEditBoxes)
				{
					if (lodEditBox.Key.W == i)
					{
						Vector4I parentChunkID = GetParentChunkID(lodEditBox.Key);
						VoxelBox value = lodEditBox.Value;
						if (dictionary.TryGetValue(parentChunkID, out var value2))
						{
							value2.Min = Vector3I.Min(in value2.Min, in value.Min);
							value2.Max = Vector3I.Max(in value2.Max, in value.Max);
							dictionary[parentChunkID] = value2;
						}
						else
						{
							dictionary[parentChunkID] = value;
						}
					}
				}
				foreach (KeyValuePair<Vector4I, VoxelBox> item in dictionary)
				{
					LodEditBoxes[item.Key] = item.Value;
				}
			}
		}
		WorldSize.LOD = num;
		RootChunkID = b;
	}

	protected virtual VoxelWorldChunk EnsureEditedChunk(in Vector4I id)
	{
		if (!EditedChunks.TryGetValue(id, out var value))
		{
			value = EnsureCachedChunk(in id);
			EditedChunks[id] = value;
		}
		return value;
	}

	protected virtual VoxelWorldChunk EnsureCachedChunk(in Vector4I id)
	{
		if (!ChunkCache.TryGet(in id, out var val))
		{
			val = CreateChunk(in id);
			ChunkCache.Create(in id, in val);
		}
		return val;
	}

	protected virtual VoxelWorldChunk EnsureChunk(in Vector4I id)
	{
		if (id.W != 0 || !EditedChunks.TryGetValue(id, out var value))
		{
			return EnsureCachedChunk(in id);
		}
		return value;
	}

	protected virtual VoxelWorldChunk CreateChunk(in Vector4I id)
	{
		return new VoxelWorldChunk
		{
			ID = id,
			Box = GetChunkBox(in id)
		};
	}

	protected virtual Entity CreateChunkEntity(VoxelWorldChunk chunk, bool physics)
	{
		if (chunk.Mesh == null)
		{
			return null;
		}
		Entity entity = new Entity();
		entity.Name = (physics ? "VoxelWorldPhysicsChunk " : "VoxelWorldChunk ") + chunk.ID.ToString();
		entity.Position = GetChunkPosition(in chunk.ID);
		entity.StreamAutoCleanup = false;
		float lodDist = GetChunkSize(in chunk.ID) * 20f;
		Piece piece = (physics ? new Piece() : new Piece(chunk.Mesh, lodDist));
		if (physics)
		{
			Collider collider = new Collider(ColliderType.Mesh);
			collider.DisableDelayLoad = true;
			collider.PartMesh = chunk.Mesh;
			collider.UpdateBounds();
			piece.Collider = collider;
		}
		piece.Name = entity.Name;
		piece.ImmediateLoad = true;
		piece.UpdateBounds();
		entity.SetPiece(piece);
		return entity;
	}

	protected virtual float[] EnsureChunkValues(VoxelWorldChunk chunk, bool forceCreate = false)
	{
		float[] array = chunk.Values;
		VoxelBox value = default;
		int num;
		if (chunk.Box.LOD != 0)
		{
			num = (LodEditBoxes.TryGetValue(chunk.ID, out value) ? 1 : 0);
			if (num != 0)
			{
				forceCreate = true;
			}
		}
		else
		{
			num = 0;
		}
		if (array == null && (forceCreate || !chunk.IsEmpty))
		{
			array = new float[ChunkVoxelDim3];
			if (Generator != null)
			{
				Generator.GetValues(chunk, array, forceCreate, out var isEmpty);
				chunk.IsEmpty = isEmpty;
				if (isEmpty && !forceCreate)
				{
					array = null;
				}
			}
			else
			{
				Array.Fill(array, -1f);
				chunk.IsEmpty = true;
			}
			chunk.Values = array;
		}
		if (num != 0)
		{
			Vector3I vox = Vector3I.Max(in value.Min, in chunk.Box.Min);
			Vector3I vox2 = Vector3I.Min(in value.Max, in chunk.Box.Max);
			Vector4I chunkID = GetChunkID(in vox, 0);
			Vector4I chunkID2 = GetChunkID(in vox2, 0);
			int stride = chunk.Box.Stride;
			int num2 = Math.Max(1, stride / ChunkSize);
			int val = Math.Max(1, ChunkSize / stride);
			for (int i = chunkID.X; i <= chunkID2.X; i += num2)
			{
				for (int j = chunkID.Y; j <= chunkID2.Y; j += num2)
				{
					for (int k = chunkID.Z; k <= chunkID2.Z; k += num2)
					{
						Vector4I key = new Vector4I(i, j, k, 0);
						if (!EditedChunks.TryGetValue(key, out var value2))
						{
							continue;
						}
						float[] values = value2.Values;
						if (values == null)
						{
							continue;
						}
						Vector3I vector3I = (value2.Box.Min - chunk.Box.Min) / stride;
						if (vector3I.X < 0 || vector3I.Y < 0 || vector3I.Z < 0)
						{
							continue;
						}
						int num3 = Math.Max(Math.Min(ChunkVoxelDim - vector3I.X, val), 1);
						int num4 = Math.Max(Math.Min(ChunkVoxelDim - vector3I.Y, val), 1);
						int num5 = Math.Max(Math.Min(ChunkVoxelDim - vector3I.Z, val), 1);
						for (int l = 0; l < num3; l++)
						{
							int num6 = l + vector3I.X;
							for (int m = 0; m < num4; m++)
							{
								int num7 = m + vector3I.Y;
								for (int n = 0; n < num5; n++)
								{
									int num8 = n + vector3I.Z;
									int num9 = (l + m * ChunkVoxelDim + n * ChunkVoxelDim2) * stride;
									int num10 = num6 + num7 * ChunkVoxelDim + num8 * ChunkVoxelDim2;
									array[num10] = values[num9];
								}
							}
						}
						chunk.IsEmpty = false;
					}
				}
			}
		}
		return array;
	}

	private void EnqueueChunkUpdates(List<VoxelWorldChunk> chunks, VoxelWorldChunkUpdateType type)
	{
		if (chunks.Count == 0)
		{
			return;
		}
		foreach (VoxelWorldChunk chunk in chunks)
		{
			VoxelWorldChunkUpdate item = new VoxelWorldChunkUpdate
			{
				Type = type,
				Chunk = chunk
			};
			switch (type)
			{
			case VoxelWorldChunkUpdateType.AddVis:
			case VoxelWorldChunkUpdateType.UpdateVis:
				item.Entity = chunk.VisEntityUpdate;
				break;
			case VoxelWorldChunkUpdateType.AddPhys:
			case VoxelWorldChunkUpdateType.UpdatePhys:
				item.Entity = chunk.PhysEntityUpdate;
				break;
			}
			UpdateList.Add(item);
		}
	}

	private void StreamChunkUpdates(List<VoxelWorldChunk> chunks, VoxelWorldChunkUpdateType type, StreamingLevelBase slev)
	{
		if (chunks.Count == 0)
		{
			return;
		}
		foreach (VoxelWorldChunk chunk in chunks)
		{
			switch (type)
			{
			case VoxelWorldChunkUpdateType.AddVis:
				StreamAddChunk(chunk, slev, physics: false);
				break;
			case VoxelWorldChunkUpdateType.RemoveVis:
				StreamRemoveChunk(chunk, slev, physics: false);
				break;
			case VoxelWorldChunkUpdateType.UpdateVis:
				StreamRemoveChunk(chunk, slev, physics: false);
				StreamAddChunk(chunk, slev, physics: false);
				break;
			case VoxelWorldChunkUpdateType.AddPhys:
				StreamAddChunk(chunk, slev, physics: true);
				break;
			case VoxelWorldChunkUpdateType.RemovePhys:
				StreamRemoveChunk(chunk, slev, physics: true);
				break;
			case VoxelWorldChunkUpdateType.UpdatePhys:
				StreamRemoveChunk(chunk, slev, physics: true);
				StreamAddChunk(chunk, slev, physics: true);
				break;
			}
		}
		slev.StreamUpdate = true;
	}

	private void StreamAddChunk(VoxelWorldChunk chunk, StreamingLevelBase slev, bool physics)
	{
		if (physics && slev.PhysicsSim == null)
		{
			return;
		}
		Entity entity = (physics ? chunk.PhysEntityUpdate : chunk.VisEntityUpdate);
		if (entity != null)
		{
			slev.AddStreamExtra(entity);
			if (physics)
			{
				chunk.PhysEntityActive = entity;
			}
			else
			{
				chunk.VisEntityActive = entity;
			}
		}
	}

	private void StreamRemoveChunk(VoxelWorldChunk chunk, StreamingLevelBase slev, bool physics)
	{
		if (physics && slev.PhysicsSim == null)
		{
			return;
		}
		Entity entity = (physics ? chunk.PhysEntityActive : chunk.VisEntityActive);
		if (entity != null)
		{
			slev.RemoveStreamExtra(entity);
			if (physics)
			{
				chunk.PhysEntityActive = null;
			}
			else
			{
				chunk.VisEntityActive = null;
			}
		}
	}

	private void AddChunkToLevel(VoxelWorldChunk chunk, Entity entity, bool physics)
	{
		Level level = TargetLevel ?? Level;
		if (level != null && (!physics || level.PhysicsSim != null) && entity != null)
		{
			level.Add(entity, temp: true);
			if (physics)
			{
				chunk.PhysEntityActive = entity;
			}
			else
			{
				chunk.VisEntityActive = entity;
			}
		}
	}

	private void RemoveChunkFromLevel(VoxelWorldChunk chunk, bool physics)
	{
		Level level = TargetLevel ?? Level;
		if (level == null || (physics && level.PhysicsSim == null))
		{
			return;
		}
		Entity entity = (physics ? chunk.PhysEntityActive : chunk.VisEntityActive);
		if (entity != null)
		{
			level.Remove(entity);
			if (physics)
			{
				chunk.PhysEntityActive = null;
			}
			else
			{
				chunk.VisEntityActive = null;
			}
		}
	}

	private float CalcChunkEdgeFactor(in Vector4I id, in Vector3I dir, Dictionary<Vector4I, VoxelWorldChunk> vischunks)
	{
		Vector4I id2 = id + new Vector4I(in dir, 0);
		if (vischunks.ContainsKey(id2))
		{
			return 0f;
		}
		Vector4I a = GetParentChunkID(in id);
		Vector4I b = GetParentChunkID(in id2);
		if (a == b)
		{
			return 0f;
		}
		if (vischunks.ContainsKey(b))
		{
			return 1f;
		}
		return 0f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3I GetMinVoxel(in Vector3D pos)
	{
		return new Vector3I(Vector3D.Floor(pos * VoxelSizeInv));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3I GetMaxVoxel(in Vector3D pos)
	{
		return new Vector3I(Vector3D.Ceiling(pos * VoxelSizeInv));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector4I GetChunkID(in Vector3I vox, int lod)
	{
		int num = ChunkSize * (1 << lod);
		return new Vector4I((vox - (vox % num + num) % num) / num, lod);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public VoxelBox GetChunkBox(in Vector4I id)
	{
		int num = 1 << id.W;
		Vector3I a = new Vector3I(id.X, id.Y, id.Z) * (ChunkSize * num);
		Vector3I max = a + (ChunkVoxelDim - 1) * num;
		return new VoxelBox
		{
			Min = a,
			Max = max,
			LOD = id.W,
			Stride = num
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3D GetChunkCenter(in Vector4I id)
	{
		int num = 1 << id.W;
		int num2 = ChunkSize * num;
		Vector3I vector3I = new Vector3I(id.X, id.Y, id.Z) * num2;
		return new Vector3D(vector3I.X, vector3I.Y, vector3I.Z) * VoxelSize + (double)num2 * 0.5 * (double)VoxelSize;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector4I GetChildChunkID(in Vector4I id)
	{
		return new Vector4I(id.X * 2, id.Y * 2, id.Z * 2, id.W - 1);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector4I GetParentChunkID(in Vector4I id)
	{
		int x = ((id.X >= 0) ? (id.X / 2) : ((id.X - 1) / 2));
		int y = ((id.Y >= 0) ? (id.Y / 2) : ((id.Y - 1) / 2));
		int z = ((id.Z >= 0) ? (id.Z / 2) : ((id.Z - 1) / 2));
		return new Vector4I(x, y, z, id.W + 1);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 GetChunkPosition(in Vector4I id)
	{
		double num = GetChunkSize(in id);
		return (new Vector3D(id.X, id.Y, id.Z) * num - TargetOrigin).ToVector3();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public float GetChunkSize(in Vector4I id)
	{
		return (float)ChunkSize * VoxelSize * (float)(1 << id.W);
	}
}
