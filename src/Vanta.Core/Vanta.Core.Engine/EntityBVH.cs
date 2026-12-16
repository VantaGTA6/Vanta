using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public class EntityBVH
{
	public struct EntityBVHNode
	{
		public int InstIndex;

		public int InstCount;

		public int ChildIndex1;

		public int ChildIndex2;

		public int Depth;

		public BoundingBox Box;
	}

	public Entity[] Insts;

	public EntityBVHNode[] Nodes;

	public int[] NodeInstInds;

	public EntityBVH(Entity[] insts)
	{
		Insts = insts;
		if (insts == null)
		{
			return;
		}
		int num = insts.Length;
		if (num <= 0)
		{
			return;
		}
		Vector3 vector = new Vector3(float.MaxValue);
		Vector3 vector2 = new Vector3(float.MinValue);
		for (int i = 0; i < num; i++)
		{
			vector = Vector3.Min(vector, Insts[i].BoundingBox.Minimum);
			vector2 = Vector3.Max(vector2, Insts[i].BoundingBox.Maximum);
		}
		int depth = 8;
		int num2 = 10;
		List<EntityBVHNode> list = new List<EntityBVHNode>();
		List<int> list2 = new List<int>();
		List<int> list3 = new List<int>();
		List<int> list4 = new List<int>();
		List<int> list5 = new List<int>();
		EntityBVHNode item = new EntityBVHNode
		{
			InstIndex = 0,
			InstCount = num,
			Depth = depth,
			Box = new BoundingBox(vector, vector2),
			ChildIndex1 = -1,
			ChildIndex2 = -1
		};
		list.Add(item);
		for (int j = 0; j < num; j++)
		{
			list2.Add(j);
		}
		for (int k = 0; k < list.Count; k++)
		{
			EntityBVHNode value = list[k];
			if (value.InstCount <= num2 || value.Depth <= 0)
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
				int num3 = list2[l + instIndex];
				Entity obj = Insts[num3];
				if (obj.BoundingBox.Contains(box) != ContainmentType.Disjoint)
				{
					list3.Add(num3);
				}
				if (obj.BoundingBox.Contains(box2) != ContainmentType.Disjoint)
				{
					list4.Add(num3);
				}
			}
			int depth2 = value.Depth - 1;
			if (list3.Count > 0)
			{
				EntityBVHNode item2 = new EntityBVHNode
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
				EntityBVHNode item3 = new EntityBVHNode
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
			EntityBVHNode value2 = list[m];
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

	public HashSet<Entity> GetEntitiesInBox(BoundingBox box)
	{
		HashSet<Entity> result = new HashSet<Entity>();
		GetEntitiesInBox(ref box, result);
		return result;
	}

	public void GetEntitiesInBox(ref BoundingBox box, HashSet<Entity> result, int nodei = 0)
	{
		EntityBVHNode entityBVHNode = Nodes[nodei];
		if (!box.Intersects(ref entityBVHNode.Box))
		{
			return;
		}
		int instIndex = entityBVHNode.InstIndex;
		int instCount = entityBVHNode.InstCount;
		if (instCount > 0)
		{
			for (int i = 0; i < instCount; i++)
			{
				int num = NodeInstInds[instIndex + i];
				Entity entity = Insts[num];
				if (box.Intersects(ref entity.BoundingBox))
				{
					result.Add(entity);
				}
			}
		}
		if (entityBVHNode.ChildIndex1 >= 0)
		{
			GetEntitiesInBox(ref box, result, entityBVHNode.ChildIndex1);
		}
		if (entityBVHNode.ChildIndex2 >= 0)
		{
			GetEntitiesInBox(ref box, result, entityBVHNode.ChildIndex2);
		}
	}
}
