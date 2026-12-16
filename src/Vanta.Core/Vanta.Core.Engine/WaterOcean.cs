using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class WaterOcean : Entity
{
	public float PlanetRadius = 6000000f;

	public WaterOcean()
	{
		CreateTiles();
	}

	public void CreateTiles()
	{
		Vector3 vector = new Vector3(0f, 0f, -0.5f);
		Vector3 vector2 = new Vector3(0f, 0f, 1f);
		float num = 0.1f;
		float num2 = 0.0001f;
		float num3 = 4f;
		Stack<BoundingBox> stack = new Stack<BoundingBox>();
		Dictionary<Vector3, Vector3> dictionary = new Dictionary<Vector3, Vector3>();
		List<BoundingBox> list = new List<BoundingBox>();
		List<ShapeVertex> list2 = new List<ShapeVertex>();
		List<ushort> list3 = new List<ushort>();
		Vector3[] array = new Vector3[6]
		{
			new Vector3(-1f, -1f, 1f),
			new Vector3(-1f, 1f, 1f),
			new Vector3(1f, 1f, 1f),
			new Vector3(1f, -1f, 1f),
			new Vector3(-1f, -1f, 1f),
			new Vector3(-1f, 1f, -1f)
		};
		Vector3[] array2 = new Vector3[6]
		{
			new Vector3(1f, 1f, 1f),
			new Vector3(1f, 1f, -1f),
			new Vector3(1f, -1f, -1f),
			new Vector3(-1f, -1f, -1f),
			new Vector3(-1f, 1f, -1f),
			new Vector3(1f, -1f, -1f)
		};
		Vector3[] array3 = new Vector3[6]
		{
			new Vector3(1f, 0f, 0f),
			new Vector3(1f, 0f, 0f),
			new Vector3(0f, 1f, 0f),
			new Vector3(1f, 0f, 0f),
			new Vector3(0f, 1f, 0f),
			new Vector3(1f, 0f, 0f)
		};
		Vector3[] array4 = new Vector3[6]
		{
			new Vector3(0f, 1f, 0f),
			new Vector3(0f, 0f, 1f),
			new Vector3(0f, 0f, 1f),
			new Vector3(0f, 0f, 1f),
			new Vector3(0f, 0f, 1f),
			new Vector3(0f, 1f, 0f)
		};
		for (int i = 0; i < 6; i++)
		{
			BoundingBox item = new BoundingBox(array[i], array2[i]);
			Vector3 vector3 = array3[i];
			Vector3 vector4 = array4[i];
			stack.Push(item);
			while (stack.Count > 0)
			{
				BoundingBox item2 = stack.Pop();
				Vector3 center = item2.Center;
				float num4 = item2.Size.Length() * 0.5f;
				float num5 = (Vector3.Normalize(center) - vector2).Length() / num4;
				if (num4 > num || (num5 < num3 && num4 > num2))
				{
					Vector3 vector5 = item2.Size * 0.5f;
					Vector3 vector6 = vector5 * vector3;
					Vector3 vector7 = vector5 * vector4;
					stack.Push(new BoundingBox(item2.Minimum, center));
					stack.Push(new BoundingBox(center - vector7, center + vector6));
					stack.Push(new BoundingBox(center, item2.Maximum));
					stack.Push(new BoundingBox(center - vector6, center + vector7));
					continue;
				}
				list.Add(item2);
				Vector3 size = item2.Size;
				Vector3 minimum = item2.Minimum;
				Vector3 vector8 = minimum + size * vector3;
				Vector3 maximum = item2.Maximum;
				Vector3 vector9 = minimum + size * vector4;
				Vector3 vector10 = Vector3.Normalize(minimum);
				Vector3 vector11 = Vector3.Normalize(vector8);
				Vector3 vector12 = Vector3.Normalize(maximum);
				Vector3 vector13 = Vector3.Normalize(vector9);
				Vector3 key = (minimum + vector8) * 0.5f;
				Vector3 key2 = (vector8 + maximum) * 0.5f;
				Vector3 key3 = (maximum + vector9) * 0.5f;
				Vector3 key4 = (vector9 + minimum) * 0.5f;
				Vector3 value = (vector10 + vector11) * 0.5f;
				Vector3 value2 = (vector11 + vector12) * 0.5f;
				Vector3 value3 = (vector12 + vector13) * 0.5f;
				Vector3 value4 = (vector13 + vector10) * 0.5f;
				dictionary[key] = value;
				dictionary[key2] = value2;
				dictionary[key3] = value3;
				dictionary[key4] = value4;
			}
			for (int j = 0; j < list.Count; j++)
			{
				BoundingBox boundingBox = list[j];
				Vector3 size2 = boundingBox.Size;
				Vector3 minimum2 = boundingBox.Minimum;
				Vector3 vector14 = minimum2 + size2 * vector3;
				Vector3 maximum2 = boundingBox.Maximum;
				Vector3 vector15 = minimum2 + size2 * vector4;
				Vector3 normal = Vector3.Normalize(minimum2);
				Vector3 normal2 = Vector3.Normalize(vector14);
				Vector3 normal3 = Vector3.Normalize(maximum2);
				Vector3 normal4 = Vector3.Normalize(vector15);
				if (!dictionary.TryGetValue(minimum2, out var value5))
				{
					value5 = normal;
				}
				if (!dictionary.TryGetValue(vector14, out var value6))
				{
					value6 = normal2;
				}
				if (!dictionary.TryGetValue(maximum2, out var value7))
				{
					value7 = normal3;
				}
				if (!dictionary.TryGetValue(vector15, out var value8))
				{
					value8 = normal4;
				}
				Vector3 value9 = (value5 - vector2) * PlanetRadius + vector;
				Vector3 value10 = (value6 - vector2) * PlanetRadius + vector;
				Vector3 value11 = (value7 - vector2) * PlanetRadius + vector;
				Vector3 value12 = (value8 - vector2) * PlanetRadius + vector;
				Vector2 texcoord = new Vector2(Vector3.Dot(minimum2, vector3), Vector3.Dot(minimum2, vector4));
				Vector2 texcoord2 = new Vector2(Vector3.Dot(vector14, vector3), Vector3.Dot(vector14, vector4));
				Vector2 texcoord3 = new Vector2(Vector3.Dot(maximum2, vector3), Vector3.Dot(maximum2, vector4));
				Vector2 texcoord4 = new Vector2(Vector3.Dot(vector15, vector3), Vector3.Dot(vector15, vector4));
				Vector3 value13 = Vector3.Normalize(Vector3.Cross(normal, vector4));
				Vector3 value14 = Vector3.Normalize(Vector3.Cross(normal2, vector4));
				Vector3 value15 = Vector3.Normalize(Vector3.Cross(normal3, vector4));
				Vector3 value16 = Vector3.Normalize(Vector3.Cross(normal4, vector4));
				Colour colour = new Colour(Noise.RandVec((uint)j), 1f);
				ShapeVertex item3 = new ShapeVertex(new Vector4(value9, 1f), in normal, in colour, in texcoord, new Vector4(value13, 0f));
				ShapeVertex item4 = new ShapeVertex(new Vector4(value10, 1f), in normal2, in colour, in texcoord2, new Vector4(value14, 0f));
				ShapeVertex item5 = new ShapeVertex(new Vector4(value11, 1f), in normal3, in colour, in texcoord3, new Vector4(value15, 0f));
				ShapeVertex item6 = new ShapeVertex(new Vector4(value12, 1f), in normal4, in colour, in texcoord4, new Vector4(value16, 0f));
				int count = list2.Count;
				list2.Add(item3);
				list2.Add(item4);
				list2.Add(item5);
				list2.Add(item6);
				list3.Add((ushort)count);
				list3.Add((ushort)(count + 1));
				list3.Add((ushort)(count + 2));
				list3.Add((ushort)(count + 2));
				list3.Add((ushort)(count + 3));
				list3.Add((ushort)count);
			}
			list.Clear();
			dictionary.Clear();
		}
		Shape shape = Shape.Create("Ocean", list2.ToArray(), list3.ToArray());
		Piece piece = new Piece(shape, PlanetRadius * 10f);
		Model obj = piece.AllModels[0];
		obj.RenderInEnvmapView = false;
		obj.RenderInShadowView = false;
		shape.SetCoreShader<RefractShader>(ShaderBucket.Translucency);
		SetPiece(piece);
		UpdateBounds();
	}

	public void Update(float elapsed)
	{
	}
}
