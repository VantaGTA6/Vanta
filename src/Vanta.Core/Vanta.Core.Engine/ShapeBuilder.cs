using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public class ShapeBuilder
{
	public Dictionary<ShapeVertex, int> VertexDict = new Dictionary<ShapeVertex, int>();

	public List<ShapeVertex> VertexList = new List<ShapeVertex>();

	public List<ushort> Indices = new List<ushort>();

	public List<MeshPolygon> Polygons = new List<MeshPolygon>();

	public List<Shape> Shapes = new List<Shape>();

	public string ShapeName = "BuiltShape";

	public bool DeduplicateVertices = true;

	public int MaxVerticesPerMesh = 65280;

	public MeshTopology Topology;

	public Vector3 PatchScaling = Vector3.One;

	public ShapeBuilder()
	{
	}

	public ShapeBuilder(string shapeName, bool deduplicateVertices = true, MeshTopology topology = MeshTopology.TriangleList)
	{
		ShapeName = shapeName;
		DeduplicateVertices = deduplicateVertices;
		Topology = topology;
	}

	private void CreateShapeAndReset()
	{
		if (Shapes.Count != 0)
		{
			_ = $"{ShapeName} Extra{Shapes.Count}";
		}
		else
		{
			_ = ShapeName;
		}
		Shape shape = Shape.Create(ShapeName, VertexList.ToArray(), Indices.ToArray(), Topology);
		if (Polygons.Count > 0)
		{
			shape.SetPolygons(Polygons.ToArray());
		}
		VertexDict.Clear();
		VertexList.Clear();
		Indices.Clear();
		Polygons.Clear();
		Shapes.Add(shape);
	}

	public void EnsureSpaceForPolygon(int vertexCount)
	{
		if (VertexList.Count + vertexCount >= MaxVerticesPerMesh)
		{
			CreateShapeAndReset();
		}
	}

	public void EndBuild()
	{
		if (VertexList.Count > 0)
		{
			CreateShapeAndReset();
		}
	}

	public int AddPolygon(int triangleCount)
	{
		int triangleIndex = Indices.Count / 3;
		MeshPolygon item = new MeshPolygon
		{
			TriangleIndex = (uint)triangleIndex,
			TriangleCount = (uint)triangleCount
		};
		int count = Polygons.Count;
		Polygons.Add(item);
		return count;
	}

	public int AddVertex(in Vector3 position, in Vector3 normal, in Colour colour, in Vector2 texcoord = default(Vector2), in Vector4 tangent = default(Vector4))
	{
		ShapeVertex v = new ShapeVertex
		{
			Position = new Vector4(position, 1f),
			Normal = normal,
			Colour = colour,
			Texcoord = texcoord,
			Tangent = tangent
		};
		return AddVertex(in v);
	}

	public int AddVertex(in Vector4 position, in Vector3 normal, in Colour colour, in Vector2 texcoord = default(Vector2), in Vector4 tangent = default(Vector4))
	{
		ShapeVertex v = new ShapeVertex
		{
			Position = position,
			Normal = normal,
			Colour = colour,
			Texcoord = texcoord,
			Tangent = tangent
		};
		return AddVertex(in v);
	}

	public int AddVertex(in ShapeVertex v, bool addIndex = true)
	{
		if (DeduplicateVertices && VertexDict.TryGetValue(v, out var value))
		{
			if (addIndex)
			{
				Indices.Add((ushort)value);
			}
			return value;
		}
		int count = VertexList.Count;
		if (DeduplicateVertices)
		{
			VertexDict.Add(v, count);
		}
		VertexList.Add(v);
		if (addIndex)
		{
			Indices.Add((ushort)count);
		}
		return count;
	}

	public void AddIndex(ushort i)
	{
		Indices.Add(i);
	}

	public void AddIndex(int i)
	{
		Indices.Add((ushort)i);
	}

	public void AddTriangle(ushort i0, ushort i1, ushort i2)
	{
		Indices.Add(i0);
		Indices.Add(i1);
		Indices.Add(i2);
	}

	public void AddPatches(ShapePatch[] patches, float detail = 1f)
	{
		if (patches == null)
		{
			return;
		}
		List<ushort> list = new List<ushort>();
		for (int i = 0; i < patches.Length; i++)
		{
			ref ShapePatch reference = ref patches[i];
			if (reference.Type != ShapePatchType.Bicubic)
			{
				continue;
			}
			Vector2 vector = reference.VC * detail;
			int num = Math.Max((int)vector.X, 3);
			int num2 = Math.Max((int)vector.Y, 3);
			int num3 = num * num2;
			EnsureSpaceForPolygon(num3);
			Vector2 vector2 = new Vector2(num - 1, num2 - 1);
			for (int j = 0; j < num3; j++)
			{
				int num4 = j % num;
				int num5 = j / num;
				Vector2 t = new Vector2(num4, num5) / vector2;
				Vector3 vector3 = FloatUtil.BicubicBezier(in t, in reference.P11, in reference.P12, in reference.P13, in reference.P14, in reference.P21, in reference.P22, in reference.P23, in reference.P24, in reference.P31, in reference.P32, in reference.P33, in reference.P34, in reference.P41, in reference.P42, in reference.P43, in reference.P44, out var norm, out var tang);
				Vector2 value = Vector2.Lerp(reference.T1, reference.T2, t.X);
				Vector2 value2 = Vector2.Lerp(reference.T3, reference.T4, t.X);
				Vector2 texcoord = Vector2.Lerp(value, value2, t.Y);
				ColourF start = ColourF.Lerp(reference.C1, reference.C2, t.X);
				ColourF end = ColourF.Lerp(reference.C3, reference.C4, t.X);
				ColourF colourF = ColourF.Lerp(start, end, t.Y);
				int num6 = AddVertex(new ShapeVertex
				{
					Position = new Vector4(vector3 * PatchScaling, 1f),
					Normal = norm,
					Colour = (Colour)colourF,
					Texcoord = texcoord,
					Tangent = new Vector4(tang, 0f)
				}, addIndex: false);
				list.Add((ushort)num6);
			}
			for (int k = 1; k < num; k++)
			{
				int num7 = k - 1;
				for (int l = 1; l < num2; l++)
				{
					int num8 = (l - 1) * num + num7;
					int num9 = l * num + num7;
					ushort num10 = list[num8];
					ushort num11 = list[num8 + 1];
					ushort num12 = list[num9];
					ushort num13 = list[num9 + 1];
					if (num10 != num11 && num10 != num12 && num11 != num12)
					{
						AddTriangle(num10, num11, num12);
					}
					if (num11 != num12 && num11 != num13 && num12 != num13)
					{
						AddTriangle(num12, num11, num13);
					}
				}
			}
			list.Clear();
		}
	}

	public static Model CreateModelFromPatches(ShapePatch[] patches, string name, float detail = 1f, float scale = 1f, Matrix3x4? matrix = null)
	{
		if (patches == null)
		{
			return null;
		}
		ShapeBuilder shapeBuilder = new ShapeBuilder(name ?? "PatchShape");
		shapeBuilder.PatchScaling = new Vector3(scale);
		shapeBuilder.AddPatches(patches, detail);
		shapeBuilder.EndBuild();
		if (shapeBuilder.Shapes.Count == 0)
		{
			return null;
		}
		Shape[] array = shapeBuilder.Shapes.ToArray();
		Mesh[] meshes = array;
		Model result = new Model(meshes);
		if (matrix.HasValue)
		{
			Shape[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				Shape.Transform(array2[i], matrix.Value);
			}
		}
		return result;
	}
}
