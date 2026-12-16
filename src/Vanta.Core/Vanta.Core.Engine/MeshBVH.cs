using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public class MeshBVH
{
	public struct Node
	{
		public int TriIndex;

		public int TriCount;

		public int ChildIndex1;

		public int ChildIndex2;

		public int Depth;

		public BoundingBox Box;
	}

	public struct Triangle
	{
		public int Index1;

		public int Index2;

		public int Index3;

		public Vector3 Vertex1;

		public Vector3 Vertex2;

		public Vector3 Vertex3;

		public BoundingBox Box;
	}

	public Triangle[] Triangles;

	public Node[] Nodes;

	public int[] NodeTriInds;

	public MeshBVH(Mesh m)
	{
		if (m == null || m.VertexData == null || m.Indices == null || m.Topology != MeshTopology.TriangleList)
		{
			return;
		}
		int vertexCount = m.VertexCount;
		Vector3[] array = new Vector3[vertexCount];
		for (int i = 0; i < vertexCount; i++)
		{
			Vector3 vertexPosition = m.GetVertexPosition(i);
			array[i] = vertexPosition;
		}
		Vector3 vector = new Vector3(float.MaxValue);
		Vector3 vector2 = new Vector3(float.MinValue);
		int num = m.Indices.Length / 3;
		Triangles = new Triangle[num];
		for (int j = 0; j < num; j++)
		{
			int num2 = j * 3;
			ushort num3 = m.Indices[num2];
			ushort num4 = m.Indices[num2 + 1];
			ushort num5 = m.Indices[num2 + 2];
			Vector3 vector3 = ((num3 < vertexCount) ? array[num3] : Vector3.Zero);
			Vector3 vector4 = ((num4 < vertexCount) ? array[num4] : Vector3.Zero);
			Vector3 vector5 = ((num5 < vertexCount) ? array[num5] : Vector3.Zero);
			Vector3 vector6 = Vector3.Min(Vector3.Min(vector3, vector4), vector5);
			Vector3 vector7 = Vector3.Max(Vector3.Max(vector3, vector4), vector5);
			vector = Vector3.Min(vector, vector6);
			vector2 = Vector3.Max(vector2, vector7);
			Triangles[j] = new Triangle
			{
				Index1 = num3,
				Index2 = num4,
				Index3 = num5,
				Vertex1 = vector3,
				Vertex2 = vector4,
				Vertex3 = vector5,
				Box = new BoundingBox(vector6, vector7)
			};
		}
		int depth = 8;
		int num6 = 10;
		List<Node> list = new List<Node>();
		List<int> list2 = new List<int>();
		List<int> list3 = new List<int>();
		List<int> list4 = new List<int>();
		List<int> list5 = new List<int>();
		Node item = new Node
		{
			TriIndex = 0,
			TriCount = num,
			Depth = depth,
			Box = new BoundingBox(vector, vector2),
			ChildIndex1 = -1,
			ChildIndex2 = -1
		};
		list.Add(item);
		for (int k = 0; k < num; k++)
		{
			list2.Add(k);
		}
		for (int l = 0; l < list.Count; l++)
		{
			Node value = list[l];
			if (value.TriCount <= num6 || value.Depth <= 0)
			{
				value.ChildIndex1 = -1;
				value.ChildIndex2 = -1;
				list[l] = value;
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
			int triIndex = value.TriIndex;
			for (int n = 0; n < value.TriCount; n++)
			{
				int num7 = list2[n + triIndex];
				ref Triangle reference = ref Triangles[num7];
				if (reference.Box.Contains(box) != ContainmentType.Disjoint)
				{
					list3.Add(num7);
				}
				if (reference.Box.Contains(box2) != ContainmentType.Disjoint)
				{
					list4.Add(num7);
				}
			}
			int depth2 = value.Depth - 1;
			if (list3.Count > 0)
			{
				Node item2 = new Node
				{
					Box = box,
					Depth = depth2,
					TriIndex = list2.Count,
					TriCount = list3.Count,
					ChildIndex1 = -1,
					ChildIndex2 = -1
				};
				value.ChildIndex1 = list.Count;
				list2.AddRange(list3);
				list.Add(item2);
			}
			if (list4.Count > 0)
			{
				Node item3 = new Node
				{
					Box = box2,
					Depth = depth2,
					TriIndex = list2.Count,
					TriCount = list4.Count,
					ChildIndex1 = -1,
					ChildIndex2 = -1
				};
				value.ChildIndex2 = list.Count;
				list2.AddRange(list4);
				list.Add(item3);
			}
			list[l] = value;
		}
		for (int num8 = 0; num8 < list.Count; num8++)
		{
			Node value2 = list[num8];
			if (value2.ChildIndex1 >= 0 || value2.ChildIndex2 >= 0)
			{
				value2.TriCount = 0;
				value2.TriIndex = -1;
				list[num8] = value2;
				continue;
			}
			int triIndex2 = value2.TriIndex;
			value2.TriIndex = list5.Count;
			list[num8] = value2;
			for (int num9 = 0; num9 < value2.TriCount; num9++)
			{
				list5.Add(list2[triIndex2 + num9]);
			}
		}
		Nodes = list.ToArray();
		NodeTriInds = list5.ToArray();
	}

	public int RayIntersect(ref Ray ray, ref float hitdist, int nodei = 0)
	{
		ref Node reference = ref Nodes[nodei];
		if (!ray.Intersects(ref reference.Box))
		{
			return -1;
		}
		int result = -1;
		int triIndex = reference.TriIndex;
		int triCount = reference.TriCount;
		if (triCount > 0)
		{
			for (int i = 0; i < triCount; i++)
			{
				int num = NodeTriInds[triIndex + i];
				ref Triangle reference2 = ref Triangles[num];
				if (ray.Intersects(ref reference2.Vertex1, ref reference2.Vertex2, ref reference2.Vertex3, out float distance) && distance < hitdist && distance > 0f)
				{
					hitdist = distance;
					result = num;
				}
			}
		}
		if (reference.ChildIndex1 >= 0)
		{
			float hitdist2 = hitdist;
			int num2 = RayIntersect(ref ray, ref hitdist2, reference.ChildIndex1);
			if (num2 >= 0 && hitdist2 < hitdist)
			{
				hitdist = hitdist2;
				result = num2;
			}
		}
		if (reference.ChildIndex2 >= 0)
		{
			float hitdist3 = hitdist;
			int num3 = RayIntersect(ref ray, ref hitdist3, reference.ChildIndex2);
			if (num3 >= 0 && hitdist3 < hitdist)
			{
				hitdist = hitdist3;
				result = num3;
			}
		}
		return result;
	}
}
