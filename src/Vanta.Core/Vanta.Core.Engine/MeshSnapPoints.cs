using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public class MeshSnapPoints
{
	public struct FindEdgeArgs
	{
		public Vector3 Pos;

		public Vector3 Norm;

		public BoundingBox SearchRegion;

		public Vector3 SnapOffset;
	}

	public struct SnapEdge
	{
		public int EdgeIndex;

		public float EdgeAngle;

		public float EdgeLength;

		public float PerpLength;

		public Vector3 Vertex1;

		public Vector3 Vertex2;

		public Vector3 BasisX;

		public Vector3 BasisY;

		public Vector3 BasisZ;

		public override string ToString()
		{
			return $"{EdgeIndex} : {EdgeAngle}° : {Vertex1} - {Vertex2} : {BasisZ}";
		}
	}

	public struct Node
	{
		public int EdgeIndex;

		public int EdgeCount;

		public int ChildIndex1;

		public int ChildIndex2;

		public int Depth;

		public BoundingBox Box;
	}

	public SnapEdge[] SnapEdges;

	public Node[] Nodes;

	public int[] NodeEdgeInds;

	public MeshSnapPoints(Mesh m)
	{
		if (m == null || m.BVH == null || m.VertexData == null || m.Indices == null || m.Topology != MeshTopology.TriangleList)
		{
			return;
		}
		MeshBVH.Triangle[] tris = m.BVH.Triangles;
		if (tris == null)
		{
			return;
		}
		Vector3[] trinorms = new Vector3[tris.Length];
		for (int i = 0; i < trinorms.Length; i++)
		{
			m.GetTriangleNormal(i, out trinorms[i]);
		}
		Dictionary<Vector3, int> vtricounts = new Dictionary<Vector3, int>();
		for (int j = 0; j < tris.Length; j++)
		{
			ref MeshBVH.Triangle reference = ref tris[j];
			vtricounts.TryGetValue(reference.Vertex1, out var value);
			vtricounts[reference.Vertex1] = value + 1;
			vtricounts.TryGetValue(reference.Vertex2, out var value2);
			vtricounts[reference.Vertex2] = value2 + 1;
			vtricounts.TryGetValue(reference.Vertex3, out var value3);
			vtricounts[reference.Vertex3] = value3 + 1;
		}
		Dictionary<Vector3, int> vtrioffsets = new Dictionary<Vector3, int>();
		int num = 0;
		foreach (KeyValuePair<Vector3, int> item4 in vtricounts)
		{
			vtrioffsets[item4.Key] = num;
			num += item4.Value;
		}
		vtricounts.Clear();
		int[] vtris = new int[num];
		for (int k = 0; k < tris.Length; k++)
		{
			ref MeshBVH.Triangle reference2 = ref tris[k];
			vtricounts.TryGetValue(reference2.Vertex1, out var value4);
			vtricounts[reference2.Vertex1] = value4 + 1;
			vtricounts.TryGetValue(reference2.Vertex2, out var value5);
			vtricounts[reference2.Vertex2] = value5 + 1;
			vtricounts.TryGetValue(reference2.Vertex3, out var value6);
			vtricounts[reference2.Vertex3] = value6 + 1;
			vtrioffsets.TryGetValue(reference2.Vertex1, out var value7);
			vtris[value7 + value4] = k;
			vtrioffsets.TryGetValue(reference2.Vertex2, out var value8);
			vtris[value8 + value5] = k;
			vtrioffsets.TryGetValue(reference2.Vertex3, out var value9);
			vtris[value9 + value6] = k;
		}
		float anglethresh = MathF.Cos(FloatUtil.DegToRad(30f));
		List<SnapEdge> snapedges = new List<SnapEdge>();
		for (int l = 0; l < tris.Length; l++)
		{
			ref MeshBVH.Triangle reference3 = ref tris[l];
			tryAddSnapEdge(l, in reference3.Vertex1, in reference3.Vertex2, in reference3.Vertex3, 0);
			tryAddSnapEdge(l, in reference3.Vertex2, in reference3.Vertex3, in reference3.Vertex1, 1);
			tryAddSnapEdge(l, in reference3.Vertex3, in reference3.Vertex1, in reference3.Vertex2, 2);
			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			void tryAddSnapEdge(int num12, in Vector3 v1, in Vector3 v2, in Vector3 v3, int ei)
			{
				vtricounts.TryGetValue(v1, out var value12);
				vtrioffsets.TryGetValue(v1, out var value13);
				bool flag = false;
				for (int num10 = 0; num10 < value12; num10++)
				{
					int num11 = vtris[value13 + num10];
					if (num11 != num12)
					{
						ref MeshBVH.Triangle reference6 = ref tris[num11];
						if (!(reference6.Vertex1 != v2) || !(reference6.Vertex2 != v2) || !(reference6.Vertex3 != v2))
						{
							flag = true;
							float num13 = Vector3.Dot(trinorms[num11], trinorms[num12]);
							if (!(num13 > anglethresh))
							{
								addSnapEdge(num12, in v1, in v2, in v3, ei, FloatUtil.RadToDeg(MathF.Acos(num13)));
								break;
							}
						}
					}
				}
				if (!flag)
				{
					addSnapEdge(num12, in v1, in v2, in v3, ei, 180f);
				}
				[MethodImpl(MethodImplOptions.AggressiveInlining)]
				void addSnapEdge(int num14, in Vector3 reference8, in Vector3 reference7, in Vector3 reference9, int num15, float eang)
				{
					Vector3 value14 = reference7 - reference8;
					Vector3 vector3 = trinorms[num14];
					Vector3 vector4 = Vector3.Normalize(value14);
					Vector3 vector5 = Vector3.Normalize(Vector3.Cross(vector3, vector4));
					float perpLength = Vector3.Dot(vector5, reference9);
					snapedges.Add(new SnapEdge
					{
						EdgeIndex = num14 * 3 + num15,
						EdgeAngle = eang,
						EdgeLength = value14.Length(),
						PerpLength = perpLength,
						Vertex1 = reference8,
						Vertex2 = reference7,
						BasisZ = vector3,
						BasisX = vector4,
						BasisY = vector5
					});
				}
			}
		}
		if (snapedges.Count == 0)
		{
			return;
		}
		SnapEdges = snapedges.ToArray();
		int depth = 8;
		int num2 = 10;
		List<Node> list = new List<Node>();
		List<int> list2 = new List<int>();
		List<int> list3 = new List<int>();
		List<int> list4 = new List<int>();
		List<int> list5 = new List<int>();
		int num3 = SnapEdges.Length;
		Vector3 vector = new Vector3(float.MaxValue);
		Vector3 vector2 = new Vector3(float.MinValue);
		for (int n = 0; n < num3; n++)
		{
			ref SnapEdge reference4 = ref SnapEdges[n];
			vector = Vector3.Min(vector, Vector3.Min(reference4.Vertex1, reference4.Vertex2));
			vector2 = Vector3.Max(vector2, Vector3.Max(reference4.Vertex1, reference4.Vertex2));
		}
		Node item = new Node
		{
			EdgeIndex = 0,
			EdgeCount = num3,
			Depth = depth,
			Box = new BoundingBox(vector, vector2),
			ChildIndex1 = -1,
			ChildIndex2 = -1
		};
		list.Add(item);
		for (int num4 = 0; num4 < num3; num4++)
		{
			list2.Add(num4);
		}
		for (int num5 = 0; num5 < list.Count; num5++)
		{
			Node value10 = list[num5];
			if (value10.EdgeCount <= num2 || value10.Depth <= 0)
			{
				value10.ChildIndex1 = -1;
				value10.ChildIndex2 = -1;
				list[num5] = value10;
				continue;
			}
			list3.Clear();
			list4.Clear();
			Vector3 minimum = value10.Box.Minimum;
			Vector3 maximum = value10.Box.Maximum;
			Vector3 center = value10.Box.Center;
			Vector3 size = value10.Box.Size;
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
			int edgeIndex = value10.EdgeIndex;
			for (int num6 = 0; num6 < value10.EdgeCount; num6++)
			{
				int num7 = list2[num6 + edgeIndex];
				ref SnapEdge reference5 = ref SnapEdges[num7];
				BoundingBox boundingBox = new BoundingBox(Vector3.Min(reference5.Vertex1, reference5.Vertex2), Vector3.Max(reference5.Vertex1, reference5.Vertex2));
				if (boundingBox.Contains(box) != ContainmentType.Disjoint)
				{
					list3.Add(num7);
				}
				if (boundingBox.Contains(box2) != ContainmentType.Disjoint)
				{
					list4.Add(num7);
				}
			}
			int depth2 = value10.Depth - 1;
			if (list3.Count > 0)
			{
				Node item2 = new Node
				{
					Box = box,
					Depth = depth2,
					EdgeIndex = list2.Count,
					EdgeCount = list3.Count,
					ChildIndex1 = -1,
					ChildIndex2 = -1
				};
				value10.ChildIndex1 = list.Count;
				list2.AddRange(list3);
				list.Add(item2);
			}
			if (list4.Count > 0)
			{
				Node item3 = new Node
				{
					Box = box2,
					Depth = depth2,
					EdgeIndex = list2.Count,
					EdgeCount = list4.Count,
					ChildIndex1 = -1,
					ChildIndex2 = -1
				};
				value10.ChildIndex2 = list.Count;
				list2.AddRange(list4);
				list.Add(item3);
			}
			list[num5] = value10;
		}
		for (int num8 = 0; num8 < list.Count; num8++)
		{
			Node value11 = list[num8];
			if (value11.ChildIndex1 >= 0 || value11.ChildIndex2 >= 0)
			{
				value11.EdgeCount = 0;
				value11.EdgeIndex = -1;
				list[num8] = value11;
				continue;
			}
			int edgeIndex2 = value11.EdgeIndex;
			value11.EdgeIndex = list5.Count;
			list[num8] = value11;
			for (int num9 = 0; num9 < value11.EdgeCount; num9++)
			{
				list5.Add(list2[edgeIndex2 + num9]);
			}
		}
		Nodes = list.ToArray();
		NodeEdgeInds = list5.ToArray();
	}

	public bool TrySnapBox(in Vector3 pos, in Vector3 norm, in Vector3 snapOffset, float snapDist, out Vector3 snapPos, out Quaternion snapOri)
	{
		snapPos = Vector3.Zero;
		snapOri = Quaternion.Identity;
		if (Nodes == null)
		{
			return false;
		}
		Vector3 vector = new Vector3(snapDist * 1.01f);
		FindEdgeArgs args = new FindEdgeArgs
		{
			Pos = pos,
			Norm = norm,
			SearchRegion = new BoundingBox(pos - vector, pos + vector),
			SnapOffset = snapOffset
		};
		float edgedist = snapDist;
		int num = FindEdge(ref args, ref edgedist);
		if (num < 0)
		{
			return false;
		}
		ref SnapEdge reference = ref SnapEdges[num];
		Vector3 vector2 = pos - reference.Vertex1;
		float num2 = Vector3.Dot(reference.BasisX, vector2);
		if (Vector3.Dot(reference.BasisY, vector2) > snapDist)
		{
			return false;
		}
		if (reference.EdgeLength >= snapDist)
		{
			float num3 = MathF.Abs(num2);
			float num4 = MathF.Abs(num2 - reference.EdgeLength);
			if (num3 < num4 && num3 <= snapDist)
			{
				num2 = snapOffset.X;
			}
			else if (num4 <= snapDist)
			{
				num2 = reference.EdgeLength - snapOffset.X;
			}
		}
		snapPos = reference.Vertex1 + reference.BasisX * num2 + reference.BasisY * snapOffset.Y + reference.BasisZ * snapOffset.Z;
		snapOri = QuaternionExt.CreateFromBasis(in reference.BasisX, in reference.BasisY, in reference.BasisZ);
		return true;
	}

	public int FindEdge(ref FindEdgeArgs args, ref float edgedist, int nodei = 0)
	{
		ref Node reference = ref Nodes[nodei];
		if (reference.Box.Contains(ref args.SearchRegion) == ContainmentType.Disjoint)
		{
			return -1;
		}
		int result = -1;
		int edgeIndex = reference.EdgeIndex;
		int edgeCount = reference.EdgeCount;
		if (edgeCount > 0)
		{
			for (int i = 0; i < edgeCount; i++)
			{
				int num = NodeEdgeInds[edgeIndex + i];
				ref SnapEdge reference2 = ref SnapEdges[num];
				if (Vector3.Dot(args.Norm, reference2.BasisZ) < 0f)
				{
					continue;
				}
				Vector3 vector = args.Pos - reference2.Vertex1;
				if (!(Math.Abs(Vector3.Dot(vector, reference2.BasisZ)) > 0.001f) && !(Vector3.Dot(vector, reference2.BasisY) < 0f))
				{
					float num2 = LineMath.PointSegmentDistance(args.Pos - reference2.BasisY * args.SnapOffset.Y, in reference2.Vertex1, in reference2.Vertex2);
					if (!(num2 >= edgedist))
					{
						edgedist = num2;
						result = num;
					}
				}
			}
		}
		if (reference.ChildIndex1 >= 0)
		{
			float edgedist2 = edgedist;
			int num3 = FindEdge(ref args, ref edgedist2, reference.ChildIndex1);
			if (num3 >= 0 && edgedist2 < edgedist)
			{
				edgedist = edgedist2;
				result = num3;
			}
		}
		if (reference.ChildIndex2 >= 0)
		{
			float edgedist3 = edgedist;
			int num4 = FindEdge(ref args, ref edgedist3, reference.ChildIndex2);
			if (num4 >= 0 && edgedist3 < edgedist)
			{
				edgedist = edgedist3;
				result = num4;
			}
		}
		return result;
	}
}
