using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public class EntityBatchBVH
{
	public struct EntityBatchBVHNode
	{
		public int InstIndex;

		public int InstCount;

		public int ChildIndex1;

		public int ChildIndex2;

		public int Depth;

		public BoundingBox Box;
	}

	public struct EntityBatchBVHInst
	{
		public BoundingBox Box;

		public Matrix4x4 TransformInv;
	}

	public EntityBatch Batch;

	public EntityBatchBVHInst[] Insts;

	public EntityBatchBVHNode[] Nodes;

	public int[] NodeInstInds;

	public BoundingBox Box;

	public EntityBatchBVH(EntityBatch batch)
	{
		Batch = batch;
		Piece piece = batch.Entity?.Piece;
		if (piece == null || batch.Data == null)
		{
			return;
		}
		int instanceCount = batch.InstanceCount;
		if (instanceCount <= 0)
		{
			return;
		}
		BoundingBox boundingBox = piece.BoundingBox;
		Vector3 vector = new Vector3(float.MaxValue);
		Vector3 vector2 = new Vector3(float.MinValue);
		Insts = new EntityBatchBVHInst[instanceCount];
		for (int i = 0; i < instanceCount; i++)
		{
			Matrix4x4 mat = batch.GetInstanceTransform(i);
			Insts[i].Box = boundingBox.Transform(in mat);
			Insts[i].TransformInv = Matrix4x4Ext.Invert(in mat);
			vector = Vector3.Min(vector, Insts[i].Box.Minimum);
			vector2 = Vector3.Max(vector2, Insts[i].Box.Maximum);
		}
		Box = new BoundingBox(vector, vector2);
		int depth = 8;
		int num = 10;
		List<EntityBatchBVHNode> list = new List<EntityBatchBVHNode>();
		List<int> list2 = new List<int>();
		List<int> list3 = new List<int>();
		List<int> list4 = new List<int>();
		List<int> list5 = new List<int>();
		EntityBatchBVHNode item = new EntityBatchBVHNode
		{
			InstIndex = 0,
			InstCount = instanceCount,
			Depth = depth,
			Box = Box,
			ChildIndex1 = -1,
			ChildIndex2 = -1
		};
		list.Add(item);
		for (int j = 0; j < instanceCount; j++)
		{
			list2.Add(j);
		}
		for (int k = 0; k < list.Count; k++)
		{
			EntityBatchBVHNode value = list[k];
			if (value.InstCount <= num || value.Depth <= 0)
			{
				value.ChildIndex1 = -1;
				value.ChildIndex2 = -1;
				list[k] = value;
				continue;
			}
			list3.Clear();
			list4.Clear();
			Vector3 minimum = value.Box.Minimum;
			Vector3 maximum = value.Box.Maximum;
			Vector3 center = value.Box.Center;
			Vector3 size = value.Box.Size;
			BoundingBox box;
			BoundingBox box2;
			if (size.X >= size.Y && size.X >= size.Z)
			{
				box = new BoundingBox(minimum, new Vector3(center.X, maximum.Y, maximum.Z));
				box2 = new BoundingBox(new Vector3(center.X, minimum.Y, minimum.Z), maximum);
			}
			else if (size.Y >= size.Z)
			{
				box = new BoundingBox(minimum, new Vector3(maximum.X, center.Y, maximum.Z));
				box2 = new BoundingBox(new Vector3(minimum.X, center.Y, minimum.Z), maximum);
			}
			else
			{
				box = new BoundingBox(minimum, new Vector3(maximum.X, maximum.Y, center.Z));
				box2 = new BoundingBox(new Vector3(minimum.X, minimum.Y, center.Z), maximum);
			}
			int instIndex = value.InstIndex;
			for (int l = 0; l < value.InstCount; l++)
			{
				int num2 = list2[l + instIndex];
				EntityBatchBVHInst entityBatchBVHInst = Insts[num2];
				if (entityBatchBVHInst.Box.Contains(box) != ContainmentType.Disjoint)
				{
					list3.Add(num2);
				}
				if (entityBatchBVHInst.Box.Contains(box2) != ContainmentType.Disjoint)
				{
					list4.Add(num2);
				}
			}
			int depth2 = value.Depth - 1;
			if (list3.Count > 0)
			{
				EntityBatchBVHNode item2 = new EntityBatchBVHNode
				{
					Box = box,
					Depth = depth2,
					InstIndex = list2.Count,
					InstCount = list3.Count,
					ChildIndex1 = -1,
					ChildIndex2 = -1
				};
				value.ChildIndex1 = list.Count;
				list2.AddRange(list3);
				list.Add(item2);
			}
			if (list4.Count > 0)
			{
				EntityBatchBVHNode item3 = new EntityBatchBVHNode
				{
					Box = box2,
					Depth = depth2,
					InstIndex = list2.Count,
					InstCount = list4.Count,
					ChildIndex1 = -1,
					ChildIndex2 = -1
				};
				value.ChildIndex2 = list.Count;
				list2.AddRange(list4);
				list.Add(item3);
			}
			list[k] = value;
		}
		for (int m = 0; m < list.Count; m++)
		{
			EntityBatchBVHNode value2 = list[m];
			if (value2.ChildIndex1 >= 0 || value2.ChildIndex2 >= 0)
			{
				value2.InstCount = 0;
				value2.InstIndex = -1;
				list[m] = value2;
				continue;
			}
			int instIndex2 = value2.InstIndex;
			value2.InstIndex = list5.Count;
			list[m] = value2;
			for (int n = 0; n < value2.InstCount; n++)
			{
				list5.Add(list2[instIndex2 + n]);
			}
		}
		Nodes = list.ToArray();
		NodeInstInds = list5.ToArray();
	}

	public bool RayIntersect(SceneRayIntersection ri, int nodei = 0)
	{
		Piece piece = Batch.Entity?.Piece;
		if (piece == null)
		{
			return false;
		}
		EntityBatchBVHNode entityBatchBVHNode = Nodes[nodei];
		if (!ri.Ray.Intersects(ref entityBatchBVHNode.Box))
		{
			return false;
		}
		bool result = false;
		int instIndex = entityBatchBVHNode.InstIndex;
		int instCount = entityBatchBVHNode.InstCount;
		if (instCount > 0)
		{
			for (int i = 0; i < instCount; i++)
			{
				int num = NodeInstInds[instIndex + i];
				EntityBatchBVHInst entityBatchBVHInst = Insts[num];
				if (ri.Ray.Intersects(ref entityBatchBVHInst.Box, out float distance) && distance < ri.CurrentHitDist && distance <= ri.MaxHitDist)
				{
					Ray ray = ri.Ray;
					ri.Ray = new Ray
					{
						Position = entityBatchBVHInst.TransformInv.MultiplyW(in ri.Ray.Position),
						Direction = entityBatchBVHInst.TransformInv.MultiplyRot(in ri.Ray.Direction)
					};
					if (piece.RayIntersect(ri, null))
					{
						ri.CurrentHitEntityInst = num;
						result = true;
					}
					ri.Ray = ray;
				}
			}
		}
		if (entityBatchBVHNode.ChildIndex1 >= 0 && RayIntersect(ri, entityBatchBVHNode.ChildIndex1))
		{
			result = true;
		}
		if (entityBatchBVHNode.ChildIndex2 >= 0 && RayIntersect(ri, entityBatchBVHNode.ChildIndex2))
		{
			result = true;
		}
		return result;
	}
}
