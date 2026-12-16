using System;
using System.Numerics;
using System.Threading;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class EntityBatch
{
	public Entity Entity;

	public byte[] Data;

	public int InstanceCount;

	public int InstanceLayout;

	public Vector4 InstanceBatchMin;

	public Vector4 InstanceBatchSize;

	public Vector4 InstanceScaleParams;

	public BoundingBox Box;
	public bool UseBoxForLodDistance;

	public EntityBatchGrid Grid;

	public EntityBatchLod[] Lods;

	public EntityBatchBVH BVH;

	public bool UpdateBoxFromBVH;

	public volatile bool UpdateRequired;

	public object SyncRoot = new object();

	public int StructureSize => InstanceLayout switch
	{
		1 => 64, 
		2 => 16, 
		3 => 64, 
		_ => 0, 
	};

	public EntityBatch(Entity entity, int count, int layout)
	{
		Entity = entity;
		InstanceCount = count;
		InstanceLayout = layout;
		Data = new byte[InstanceCount * StructureSize];
	}

	public EntityBatch(Entity entity, int count, int layout, in Vector4 bmin, in Vector4 bsiz, in Vector4 sparams)
		: this(entity, count, layout)
	{
		InstanceBatchMin = bmin;
		InstanceBatchSize = bsiz;
		InstanceScaleParams = sparams;
		Box = new BoundingBox(InstanceBatchMin.XYZ(), InstanceBatchMin.XYZ() + InstanceBatchSize.XYZ());
	}

	public void InitGrid(int sizex, int sizey, float cellSize)
	{
		Grid = new EntityBatchGrid(sizex, sizey, cellSize, Box, GetInstancePositions(), Data, StructureSize);
	}

	public void InitGrid(int maxsize = 32)
	{
		Vector3 vector = InstanceBatchSize.XYZ();
		float num = vector.X / (float)maxsize;
		float num2 = vector.Y / (float)maxsize;
		float cellSize;
		int sizex;
		int sizey;
		if (num >= num2)
		{
			cellSize = num;
			sizex = maxsize;
			sizey = (int)(vector.Y / num) + 1;
		}
		else
		{
			cellSize = num2;
			sizey = maxsize;
			sizex = (int)(vector.X / num2) + 1;
		}
		_ = 1f;
		InitGrid(sizex, sizey, cellSize);
	}

	public void InitLods(params float[] dists)
	{
		if (dists == null || dists.Length == 0)
		{
			Lods = new EntityBatchLod[1];
			Lods[0] = new EntityBatchLod(this, 5000f);
			return;
		}
		Lods = new EntityBatchLod[dists.Length];
		for (int i = 0; i < dists.Length; i++)
		{
			Lods[i] = new EntityBatchLod(this, dists[i]);
		}
	}

	public void Rebuild(byte[] data, int count)
	{
		Monitor.Enter(SyncRoot);
		Data = data;
		InstanceCount = count;
		if (Grid != null)
		{
			int sizeX = Grid.SizeX;
			int sizeY = Grid.SizeY;
			float cellSizeInit = Grid.CellSizeInit;
			InitGrid(sizeX, sizeY, cellSizeInit);
		}
		if (Lods != null)
		{
			for (int i = 0; i < Lods.Length; i++)
			{
				Lods[i].ReInit();
			}
		}
		else
		{
			Entity.UpdateRenderable = true;
		}
		BVH = null;
		UpdateRequired = true;
		Monitor.Exit(SyncRoot);
	}

	public void StreamingUpdate(in Vector3 spos)
	{
		if (Lods == null || Grid == null)
		{
			return;
		}
		Monitor.Enter(SyncRoot);
		int sizeX = Grid.SizeX;
		int sizeY = Grid.SizeY;
		Vector3 cellSize = Grid.CellSize;
		float z = Box.Minimum.Z;
		float z2 = Box.Maximum.Z;
		for (int i = 0; i < Lods.Length; i++)
		{
			Lods[i].BeginUpdate();
		}
		for (int j = 0; j < sizeY; j++)
		{
			for (int k = 0; k < sizeX; k++)
			{
				int num = j * sizeX + k;
				EntityBatchGridCell entityBatchGridCell = Grid.Cells[num];
				if (entityBatchGridCell == null)
				{
					continue;
				}
				for (int l = 0; l < Lods.Length; l++)
				{
					EntityBatchLod entityBatchLod = Lods[l];
					float lodDist = entityBatchLod.LodDist;
					Vector3 vector = Box.Minimum + cellSize * new Vector3(k, j, 0f);
					Vector3 vector2 = vector + cellSize;
					Vector3 vector3 = spos - new Vector3(lodDist);
					Vector3 vector4 = spos + new Vector3(lodDist);
					if (vector3.X <= vector2.X && vector4.X >= vector.X && vector3.Y <= vector2.Y && vector4.Y >= vector.Y && vector3.Z <= z2 && vector4.Z >= z)
					{
						byte[] instData = entityBatchGridCell.InstData;
						Buffer.BlockCopy(instData, 0, entityBatchLod.Data, entityBatchLod.InstanceCount * StructureSize, instData.Length);
						entityBatchLod.InstanceCount += entityBatchGridCell.Count;
						entityBatchLod.AddCellID(num);
						break;
					}
				}
			}
		}
		for (int m = 0; m < Lods.Length; m++)
		{
			Lods[m].EndUpdate();
		}
		Monitor.Exit(SyncRoot);
	}

	public void EnsureBVH()
	{
		if (BVH == null)
		{
			BuildBVH();
		}
	}

	public void BuildBVH()
	{
		if (Entity?.Piece == null)
		{
			return;
		}
		BVH = new EntityBatchBVH(this);
		if (!UpdateBoxFromBVH || Entity == null)
		{
			return;
		}
		BoundingBox box = BVH.Box;
		BoundingSphere boundingSphere = new BoundingSphere(box.Center, box.Size.Length() * 0.5f);
		Entity.BoundingBox = box;
		Entity.BoundingSphere = boundingSphere;
		if (Lods != null)
		{
			for (int i = 0; i < Lods.Length; i++)
			{
				EntityBatchLod entityBatchLod = Lods[i];
				if (entityBatchLod != null && entityBatchLod.RenderEntity != null)
				{
					entityBatchLod.RenderEntity.BoundingBox = box;
					entityBatchLod.RenderEntity.BoundingSphere = boundingSphere;
				}
			}
		}
		UpdateBoxFromBVH = false;
	}

	public bool RayIntersect(SceneRayIntersection ri)
	{
		if (BVH == null)
		{
			EnsureBVH();
		}
		if (BVH == null)
		{
			return false;
		}
		return BVH.RayIntersect(ri);
	}

	public Vector3[] GetInstancePositions()
	{
		Vector3[] array = new Vector3[InstanceCount];
		if (InstanceLayout == 1)
		{
			EntityBatchInstance1[] array2 = BufferUtil.ReadArray<EntityBatchInstance1>(Data, 0, InstanceCount);
			for (int i = 0; i < InstanceCount; i++)
			{
				array[i] = array2[i].GetPosition();
			}
		}
		else if (InstanceLayout == 2)
		{
			EntityBatchInstance2[] array3 = BufferUtil.ReadArray<EntityBatchInstance2>(Data, 0, InstanceCount);
			for (int j = 0; j < InstanceCount; j++)
			{
				array[j] = array3[j].GetPosition(in Box);
			}
		}
		else if (InstanceLayout == 3)
		{
			EntityBatchInstance3[] array4 = BufferUtil.ReadArray<EntityBatchInstance3>(Data, 0, InstanceCount);
			for (int k = 0; k < InstanceCount; k++)
			{
				array[k] = array4[k].GetPosition();
			}
		}
		return array;
	}

	public Matrix4x4[] GetInstanceTransforms()
	{
		Matrix4x4[] array = new Matrix4x4[InstanceCount];
		for (int i = 0; i < InstanceCount; i++)
		{
			array[i] = GetInstanceTransform(i);
		}
		return array;
	}

	public virtual Matrix4x4 GetInstanceTransform(int i)
	{
		if (i < 0)
		{
			return Matrix4x4.Identity;
		}
		if (i >= InstanceCount)
		{
			return Matrix4x4.Identity;
		}
		int structureSize = StructureSize;
		int i2 = i * structureSize;
		if (InstanceLayout == 1)
		{
			return BufferUtil.ReadStruct<EntityBatchInstance1>(Data, i2).GetTransform();
		}
		if (InstanceLayout == 2)
		{
			EntityBatchInstance2 entityBatchInstance = BufferUtil.ReadStruct<EntityBatchInstance2>(Data, i2);
			float x = InstanceScaleParams.X;
			float scrng = InstanceScaleParams.Y - x;
			_ = InstanceScaleParams;
			return entityBatchInstance.GetTransform(in Box, x, scrng, i, InstanceBatchSize.W == 1f);
		}
		return Matrix4x4.Identity;
	}

	public virtual void SetInstanceTransform(int i, in Matrix4x4 imat)
	{
		if (i < 0 || i >= InstanceCount)
		{
			return;
		}
		int structureSize = StructureSize;
		int i2 = i * structureSize;
		if (InstanceLayout == 1)
		{
			EntityBatchInstance1 s = BufferUtil.ReadStruct<EntityBatchInstance1>(Data, i2);
			s.SetTransform(in imat);
			BufferUtil.WriteStruct(Data, i2, ref s);
		}
		else if (InstanceLayout == 2)
		{
			EntityBatchInstance2 s2 = BufferUtil.ReadStruct<EntityBatchInstance2>(Data, i2);
			float x = InstanceScaleParams.X;
			float scrng = InstanceScaleParams.Y - x;
			_ = InstanceScaleParams;
			s2.SetTransform(new BoundingBox(InstanceBatchMin.XYZ(), InstanceBatchMin.XYZ() + InstanceBatchSize.XYZ()), x, scrng, in imat, i, InstanceBatchSize.W == 1f);
			BufferUtil.WriteStruct(Data, i2, ref s2);
		}
		if (Lods != null)
		{
			if (Grid?.InstCellIndex != null && i < Grid.InstCellIndex.Length)
			{
				int num = Grid.InstCellIndex[i];
				int i3 = Grid.InstIndexInCell[i];
				Grid.Cells[num].UpdateInstance(Data, StructureSize, i3);
			}
			EntityBatchLod[] lods = Lods;
			foreach (EntityBatchLod entityBatchLod in lods)
			{
				if (entityBatchLod != null)
				{
					entityBatchLod.ForceUpdateFlag = true;
				}
			}
		}
		else
		{
			UpdateRequired = true;
		}
		UpdateBoxFromBVH = true;
		BVH = null;
		if ((Entity?.Level?.Level ?? Entity?.Level) is StreamingLevelBase streamingLevelBase)
		{
			streamingLevelBase.StreamUpdateRequest = true;
		}
	}

	public virtual object GetInstance(int i)
	{
		if (i < 0)
		{
			return null;
		}
		if (i >= InstanceCount)
		{
			return null;
		}
		return ReadInstance(Data, i * StructureSize, InstanceLayout);
	}

	public static object ReadInstance(byte[] data, int offset, int layout)
	{
		return layout switch
		{
			1 => (object)BufferUtil.ReadStruct<EntityBatchInstance1>(data, offset), 
			2 => BufferUtil.ReadStruct<EntityBatchInstance2>(data, offset), 
			3 => BufferUtil.ReadStruct<EntityBatchInstance3>(data, offset), 
			_ => null, 
		};
	}

	public static void WriteInstance(byte[] data, int offset, int layout, object instance)
	{
		switch (layout)
		{
		case 1:
			if (instance is EntityBatchInstance1 s2)
			{
				BufferUtil.WriteStruct(data, offset, ref s2);
			}
			break;
		case 2:
			if (instance is EntityBatchInstance2 s3)
			{
				BufferUtil.WriteStruct(data, offset, ref s3);
			}
			break;
		case 3:
			if (instance is EntityBatchInstance3 s)
			{
				BufferUtil.WriteStruct(data, offset, ref s);
			}
			break;
		}
	}

	public virtual void DeleteInstances(int[] ids)
	{
		if (ids == null || ids.Length == 0)
		{
			return;
		}
		bool[] array = new bool[InstanceCount];
		int num = 0;
		foreach (int num2 in ids)
		{
			if (num2 >= 0 && num2 < array.Length)
			{
				array[num2] = true;
				num++;
			}
		}
		if (num == 0)
		{
			return;
		}
		int structureSize = StructureSize;
		int num3 = InstanceCount - num;
		byte[] array2 = new byte[num3 * structureSize];
		int num4 = 0;
		for (int j = 0; j < InstanceCount; j++)
		{
			if (!array[j])
			{
				Buffer.BlockCopy(Data, j * structureSize, array2, num4 * structureSize, structureSize);
				num4++;
			}
		}
		Rebuild(array2, num3);
	}

	public virtual int[] CreateInstances(BaseCreateArgs[] args)
	{
		if (args == null)
		{
			return null;
		}
		if (args.Length == 0)
		{
			return null;
		}
		int structureSize = StructureSize;
		int num = InstanceCount + args.Length;
		byte[] array = new byte[num * structureSize];
		bool[] array2 = new bool[num];
		int num2 = InstanceCount;
		int[] array3 = new int[args.Length];
		for (int i = 0; i < args.Length; i++)
		{
			ref BaseCreateArgs reference = ref args[i];
			int num3 = reference.InstanceID;
			if (num3 < 0)
			{
				num3 = num2;
				num2++;
			}
			array3[i] = num3;
			array2[num3] = true;
			object obj = reference.InstanceData;
			if (obj == null)
			{
				obj = CreateInstance(in reference);
			}
			if (obj != null)
			{
				WriteInstance(array, num3 * structureSize, InstanceLayout, obj);
			}
		}
		int num4 = 0;
		for (int j = 0; j < num; j++)
		{
			if (!array2[j])
			{
				Buffer.BlockCopy(Data, num4 * structureSize, array, j * structureSize, structureSize);
				num4++;
			}
		}
		Rebuild(array, num);
		return array3;
	}

	public virtual object CreateInstance(in BaseCreateArgs args)
	{
		Matrix4x4 imat = args.Transform.ToMatrix4x4();
		if (InstanceLayout == 1)
		{
			EntityBatchInstance1 entityBatchInstance = default;
			entityBatchInstance.SetTransform(in imat);
			return entityBatchInstance;
		}
		if (InstanceLayout == 2)
		{
			EntityBatchInstance2 entityBatchInstance2 = default;
			float x = InstanceScaleParams.X;
			float scrng = InstanceScaleParams.Y - x;
			_ = InstanceScaleParams;
			entityBatchInstance2.SetTransform(new BoundingBox(InstanceBatchMin.XYZ(), InstanceBatchMin.XYZ() + InstanceBatchSize.XYZ()), x, scrng, in imat, args.InstanceID, InstanceBatchSize.W == 1f);
			return entityBatchInstance2;
		}
		return null;
	}
}
