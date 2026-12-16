using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class Shape : Mesh
{
	public Collider Collider;

	public static VertexLayout ShapeVertexLayout = new VertexLayout("PNCTX");

	public Shape(string vertexLayout = null)
	{
		VertexLayout = ((vertexLayout != null) ? new VertexLayout(vertexLayout) : ShapeVertexLayout);
		VertexStride = VertexLayout.Stride;
	}

	public ShapeVertex[] GetVertices()
	{
		if (VertexData == null)
		{
			return null;
		}
		if (VertexData.Length != VertexCount * VertexStride)
		{
			return null;
		}
		return BufferUtil.ReadArray<ShapeVertex>(VertexData, 0, VertexCount);
	}

	public void SetVertices(Vector4[] v)
	{
		if (v != null)
		{
			int num = v.Length;
			byte[] array = new byte[num * VertexStride];
			for (int i = 0; i < num; i++)
			{
				BufferUtil.WriteVector4(array, i * VertexStride, ref v[i]);
			}
			VertexData = array;
			VertexCount = num;
		}
	}

	public void SetVertices(ShapeVertex[] v)
	{
		if (v != null)
		{
			VertexData = BufferUtil.GetByteArray(v);
			VertexCount = v.Length;
		}
	}

	public void SetIndices(ushort[] i)
	{
		Indices = i;
	}

	public static Shape Create(string name, ShapeVertex[] verts, ushort[] inds, MeshTopology topology = MeshTopology.TriangleList)
	{
		Shape shape = new Shape();
		shape.Name = name;
		shape.Topology = topology;
		shape.SetDefaultShader();
		shape.SetVertices(verts);
		shape.SetIndices(inds);
		shape.UpdateBounds();
		shape.BuildBVH();
		return shape;
	}

	public static Shape Create(string name, Vector4[] verts, ushort[] inds, MeshTopology topology = MeshTopology.TriangleList)
	{
		Shape shape = new Shape("P");
		shape.Name = name;
		shape.Topology = topology;
		shape.SetDefaultShader();
		shape.SetVertices(verts);
		shape.SetIndices(inds);
		shape.UpdateBounds();
		shape.BuildBVH();
		return shape;
	}

	public static Shape CreatePart(EditablePartShape shape, Vector3 size, uint rgba, bool recenter = true)
	{
		return shape switch
		{
			EditablePartShape.Box => CreateBox(size, rgba), 
			EditablePartShape.Sphere => CreateSphere(3, invert: false, size.X, rgba), 
			EditablePartShape.Capsule => CreateCapsule(4, invert: false, size.X, size.Y, recenter, rgba), 
			EditablePartShape.Cylinder => CreateCylinder(4, invert: false, size.X, size.Y, recenter, rgba), 
			EditablePartShape.ConeLight => CreateConeLight(3, invert: false, size.X, size.Y), 
			EditablePartShape.Cone => CreateCone(3, invert: false, size.X, size.Y, rgba), 
			_ => null, 
		};
	}

	public static Shape CreateBox(Vector3 size, uint rgba = uint.MaxValue, float density = 0f, Matrix3x4? matrix = null)
	{
		Vector3 vector = size * 0.5f;
		Vector3 vector2 = -size * 0.5f;
		Colour colour = Colour.FromRgba(rgba);
		ShapeVertex[] array = new ShapeVertex[24]
		{
			new ShapeVertex(new Vector4(vector2.X, vector2.Y, vector2.Z, 1f), new Vector3(0f, 0f, -1f), in colour, new Vector2(0f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector.X, vector2.Y, vector2.Z, 1f), new Vector3(0f, 0f, -1f), in colour, new Vector2(1f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector2.X, vector.Y, vector2.Z, 1f), new Vector3(0f, 0f, -1f), in colour, new Vector2(0f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector.X, vector.Y, vector2.Z, 1f), new Vector3(0f, 0f, -1f), in colour, new Vector2(1f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector2.X, vector2.Y, vector.Z, 1f), new Vector3(0f, 0f, 1f), in colour, new Vector2(1f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector.X, vector2.Y, vector.Z, 1f), new Vector3(0f, 0f, 1f), in colour, new Vector2(0f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector2.X, vector.Y, vector.Z, 1f), new Vector3(0f, 0f, 1f), in colour, new Vector2(1f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector.X, vector.Y, vector.Z, 1f), new Vector3(0f, 0f, 1f), in colour, new Vector2(0f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector2.X, vector2.Y, vector2.Z, 1f), new Vector3(0f, -1f, 0f), in colour, new Vector2(0f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector.X, vector2.Y, vector2.Z, 1f), new Vector3(0f, -1f, 0f), in colour, new Vector2(1f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector2.X, vector2.Y, vector.Z, 1f), new Vector3(0f, -1f, 0f), in colour, new Vector2(0f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector.X, vector2.Y, vector.Z, 1f), new Vector3(0f, -1f, 0f), in colour, new Vector2(1f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector2.X, vector.Y, vector2.Z, 1f), new Vector3(0f, 1f, 0f), in colour, new Vector2(1f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector.X, vector.Y, vector2.Z, 1f), new Vector3(0f, 1f, 0f), in colour, new Vector2(0f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector2.X, vector.Y, vector.Z, 1f), new Vector3(0f, 1f, 0f), in colour, new Vector2(1f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector.X, vector.Y, vector.Z, 1f), new Vector3(0f, 1f, 0f), in colour, new Vector2(0f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector2.X, vector2.Y, vector2.Z, 1f), new Vector3(-1f, 0f, 0f), in colour, new Vector2(0f, 0f), new Vector4(0f, 1f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector2.X, vector.Y, vector2.Z, 1f), new Vector3(-1f, 0f, 0f), in colour, new Vector2(1f, 0f), new Vector4(0f, 1f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector2.X, vector2.Y, vector.Z, 1f), new Vector3(-1f, 0f, 0f), in colour, new Vector2(0f, 1f), new Vector4(0f, 1f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector2.X, vector.Y, vector.Z, 1f), new Vector3(-1f, 0f, 0f), in colour, new Vector2(1f, 1f), new Vector4(0f, 1f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector.X, vector2.Y, vector2.Z, 1f), new Vector3(1f, 0f, 0f), in colour, new Vector2(0f, 1f), new Vector4(0f, 1f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector.X, vector.Y, vector2.Z, 1f), new Vector3(1f, 0f, 0f), in colour, new Vector2(1f, 1f), new Vector4(0f, 1f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector.X, vector2.Y, vector.Z, 1f), new Vector3(1f, 0f, 0f), in colour, new Vector2(0f, 0f), new Vector4(0f, 1f, 0f, 0f)),
			new ShapeVertex(new Vector4(vector.X, vector.Y, vector.Z, 1f), new Vector3(1f, 0f, 0f), in colour, new Vector2(1f, 0f), new Vector4(0f, 1f, 0f, 0f))
		};
		ushort[] inds = new ushort[36]
		{
			0, 2, 1, 1, 2, 3, 4, 5, 6, 5,
			7, 6, 8, 9, 10, 9, 11, 10, 12, 14,
			13, 13, 14, 15, 16, 18, 17, 17, 18, 19,
			20, 21, 22, 21, 23, 22
		};
		if (matrix.HasValue)
		{
			TransformVertices(array, matrix.Value);
		}
		Shape shape = Create("Box", array, inds);
		if (density != 0f)
		{
			Collider collider = new Collider(ColliderType.Box);
			collider.PartSize = size;
			collider.Mass = size.X * size.Y * size.Z * density * 1000f;
			collider.PartTransform = (matrix.HasValue ? matrix.Value : Matrix3x4.Identity);
			collider.ComputeBodyInertia();
			shape.Collider = collider;
		}
		return shape;
	}

	public static Shape CreateCapsule(int detail = 4, bool invert = false, float radius = 1f, float length = 0f, bool recenter = false, uint rgba = uint.MaxValue, Matrix3x4? matrix = null, float density = 0f)
	{
		Colour colour = Colour.FromRgba(rgba);
		List<Vector4> list = new List<Vector4>();
		List<MeshTriangle> list2 = new List<MeshTriangle>();
		float num = (recenter ? (length * -0.5f) : 0f);
		list.Add(new Vector4(0f, -1f, 0f, 0f));
		list.Add(new Vector4(0f, 1f, 0f, 1f));
		int num2 = detail * 4;
		int num3 = 1 - detail;
		int num4 = detail - 1;
		int num5 = num2 - 1;
		int num6 = 2 + (detail - 1) * 2;
		float num7 = 1f / (float)detail;
		float num8 = 1f / (float)num2;
		float num9 = (float)Math.PI / 2f;
		float num10 = (float)Math.PI * 2f;
		for (int i = 0; i < num2; i++)
		{
			float x = (float)i * num8 * num10;
			float num11 = MathF.Sin(x);
			float num12 = MathF.Cos(x);
			for (int j = num3; j < detail; j++)
			{
				float x2 = (float)j * num7 * num9;
				float y = MathF.Sin(x2);
				float num13 = MathF.Cos(x2);
				float w = ((j > 0) ? 1f : 0f);
				list.Add(new Vector4(num11 * num13, y, num12 * num13, w));
				if (j == 0)
				{
					list.Add(new Vector4(num11 * num13, y, num12 * num13, 1f));
				}
			}
		}
		for (int k = 0; k < num2; k++)
		{
			int num14 = 2 + k * num6;
			int num15 = num14 + num6;
			int num16 = num15 - 1;
			int i2 = num16 + num6;
			if (k == num5)
			{
				num15 = 2;
				i2 = 1 + num6;
			}
			list2.Add(new MeshTriangle(0, num15, num14));
			for (int l = num3; l <= num4; l++)
			{
				int num17 = l - num3;
				int num18 = num14 + num17;
				int num19 = num18 + num6;
				int num20 = num18 + 1;
				if (k == num5)
				{
					num19 = 2 + num17;
				}
				int i3 = num19 + 1;
				list2.Add(new MeshTriangle(num18, num19, num20));
				list2.Add(new MeshTriangle(num20, num19, i3));
			}
			list2.Add(new MeshTriangle(1, num16, i2));
		}
		ShapeVertex[] array = new ShapeVertex[list.Count];
		for (int m = 0; m < list.Count; m++)
		{
			Vector4 v = list[m];
			array[m] = new ShapeVertex(new Vector4(v.XYZ() * radius + new Vector3(0f, v.W * length + num, 0f), v.W), v.XYZ(), in colour);
		}
		ushort[] array2 = new ushort[list2.Count * 3];
		for (int n = 0; n < list2.Count; n++)
		{
			MeshTriangle meshTriangle = list2[n];
			int num21 = n * 3;
			array2[num21] = (ushort)meshTriangle.Index1;
			array2[num21 + 1] = (ushort)(invert ? meshTriangle.Index3 : meshTriangle.Index2);
			array2[num21 + 2] = (ushort)(invert ? meshTriangle.Index2 : meshTriangle.Index3);
		}
		if (matrix.HasValue)
		{
			TransformVertices(array, matrix.Value);
		}
		Shape shape = Create("Capsule", array, array2);
		if (density != 0f)
		{
			Collider collider = new Collider(ColliderType.Capsule);
			collider.PartSize = new Vector3(radius, length, 0f);
			collider.Mass = (4.1887903f * radius * radius * radius + (float)Math.PI * radius * radius * length) * density * 1000f;
			collider.ComputeBodyInertia();
			shape.Collider = collider;
		}
		return shape;
	}

	public static Shape CreateCone(int detail = 4, bool invert = false, float radius = 1f, float height = 0f, uint rgba = uint.MaxValue)
	{
		List<ShapeVertex> list = new List<ShapeVertex>();
		List<ushort> list2 = new List<ushort>();
		Colour colour = Colour.FromRgba(rgba);
		int num = detail * 8;
		float num2 = 0.0001f;
		bool flag = false;
		Vector3 normal = -Vector3.UnitZ;
		Vector3 zero = Vector3.Zero;
		list.Add(new ShapeVertex(new Vector4(zero, 1f), in normal, in colour, Vector2.Zero, Vector4.UnitX));
		for (int i = 0; i < num; i++)
		{
			float x = (float)i / (float)num * ((float)Math.PI * 2f);
			Vector3 vector = new Vector3(MathF.Sin(x), MathF.Cos(x), 0f);
			Vector3 vector2 = vector * radius;
			list.Add(new ShapeVertex(new Vector4(zero + vector2, 1f), in normal, in colour, new Vector2(vector.X, vector.Y), Vector4.UnitX));
			ushort num3 = (ushort)(1 + i);
			ushort num4 = (ushort)(1 + (i + 1) % num);
			list2.Add(0);
			list2.Add(invert ? num4 : num3);
			list2.Add(invert ? num3 : num4);
		}
		int count = list.Count;
		Vector3 vector3 = new Vector3(0f, 0f, height);
		Vector3 vector4 = new Vector3(0f, 0f, height - height * num2);
		int num5 = Math.Max(num / 4, 1);
		int num6 = num5 + 1;
		for (int j = 0; j < num; j++)
		{
			float x2 = (float)j / (float)num;
			Vector3 vector5 = new Vector3(list[1 + j].Texcoord, 0f);
			Vector3 vector6 = vector5 * radius;
			Vector3 vector7 = vector6 * num2;
			Vector3 vector8 = Vector3.Normalize(vector3 - (zero + vector6));
			Vector3 vector9 = Vector3.Normalize(Vector3.Cross(vector5, Vector3.UnitZ));
			Vector3 normal2 = Vector3.Normalize(Vector3.Cross(vector8, vector9));
			Vector3 value = zero + vector6;
			Vector3 value2 = vector4 + vector7;
			Vector2 value3 = new Vector2(x2, 0f);
			Vector2 value4 = new Vector2(x2, 1f);
			for (int k = 0; k < num6; k++)
			{
				float amount = MathF.Pow((float)k / (float)num5, 0.333f);
				Vector3 value5 = Vector3.Lerp(value, value2, amount);
				Vector2 texcoord = Vector2.Lerp(value3, value4, amount);
				list.Add(new ShapeVertex(new Vector4(value5, 1f), in normal2, in colour, in texcoord, new Vector4(vector9, 0f)));
			}
			int num7 = count + j * num6;
			int num8 = count + (j + 1) % num * num6;
			for (int l = 0; l < num5; l++)
			{
				ushort num9 = (ushort)(num7 + l);
				ushort num10 = (ushort)(num8 + l);
				ushort num11 = (ushort)(num9 + 1);
				ushort item = (ushort)(num10 + 1);
				list2.Add(num9);
				list2.Add(invert ? num10 : num11);
				list2.Add(invert ? num11 : num10);
				list2.Add(invert ? num11 : num10);
				list2.Add(invert ? num10 : num11);
				list2.Add(item);
			}
		}
		if (flag)
		{
			ushort item2 = (ushort)list.Count;
			list.Add(new ShapeVertex(new Vector4(vector3, 1f), Vector3.UnitZ, in colour, Vector2.Zero, Vector4.UnitX));
			for (int m = 0; m < num; m++)
			{
				ushort num12 = (ushort)(count + m * num6 + num5);
				ushort num13 = (ushort)(count + (m + 1) % num * num6 + num5);
				list2.Add(item2);
				list2.Add(invert ? num12 : num13);
				list2.Add(invert ? num13 : num12);
			}
		}
		return Create("Cone", list.ToArray(), list2.ToArray());
	}

	public static Shape CreateConeLight(int detail = 3, bool invert = false, float radius = 1f, float height = 0f)
	{
		List<Matrix3x4> list = new List<Matrix3x4>();
		List<Matrix3x4> list2 = new List<Matrix3x4>();
		List<Matrix3x4> list3 = new List<Matrix3x4>();
		list3.Clear();
		list3.Add(new Matrix3x4(new Vector4(0f, 0f, 0f, 0f), new Vector4(0f - radius, 0f, height, 1f), new Vector4(0f, 0f - radius, height, 1f)));
		list3.Add(new Matrix3x4(new Vector4(0f, 0f, 0f, 0f), new Vector4(0f, radius, height, 1f), new Vector4(0f - radius, 0f, height, 1f)));
		list3.Add(new Matrix3x4(new Vector4(0f, 0f, 0f, 0f), new Vector4(radius, 0f, height, 1f), new Vector4(0f, radius, height, 1f)));
		list3.Add(new Matrix3x4(new Vector4(0f, 0f, 0f, 0f), new Vector4(0f, 0f - radius, height, 1f), new Vector4(radius, 0f, height, 1f)));
		for (int i = 0; i < detail; i++)
		{
			foreach (Matrix3x4 item in list3)
			{
				Vector4 r = item.Row1;
				Vector4 r2 = item.Row2;
				Vector4 r3 = item.Row3;
				Vector4 r4 = new Vector4(Vector3.Normalize((r2 + r3).XYZ() * 0.5f), 1f);
				list2.Add(new Matrix3x4(in r, in r2, in r4));
				list2.Add(new Matrix3x4(in r, in r4, in r3));
			}
			list3 = list2;
			list2 = new List<Matrix3x4>();
		}
		list.AddRange(list3);
		list3.Clear();
		list3.Add(new Matrix3x4(new Vector4(0f, 0f, radius + height, 1f), new Vector4(0f, 0f - radius, height, 1f), new Vector4(0f - radius, 0f, height, 1f)));
		list3.Add(new Matrix3x4(new Vector4(0f, 0f, radius + height, 1f), new Vector4(0f - radius, 0f, height, 1f), new Vector4(0f, radius, height, 1f)));
		list3.Add(new Matrix3x4(new Vector4(0f, 0f, radius + height, 1f), new Vector4(0f, radius, height, 1f), new Vector4(radius, 0f, height, 1f)));
		list3.Add(new Matrix3x4(new Vector4(0f, 0f, radius + height, 1f), new Vector4(radius, 0f, height, 1f), new Vector4(0f, 0f - radius, height, 1f)));
		for (int j = 0; j < detail; j++)
		{
			foreach (Matrix3x4 item2 in list3)
			{
				Vector4 r5 = item2.Row1;
				Vector4 r6 = item2.Row2;
				Vector4 r7 = item2.Row3;
				Vector4 r8 = new Vector4(Vector3.Normalize((r5 + r6).XYZ() * 0.5f), 1f);
				Vector4 r9 = new Vector4(Vector3.Normalize((r6 + r7).XYZ() * 0.5f), 1f);
				Vector4 r10 = new Vector4(Vector3.Normalize((r7 + r5).XYZ() * 0.5f), 1f);
				list2.Add(new Matrix3x4(in r5, in r8, in r10));
				list2.Add(new Matrix3x4(in r8, in r6, in r9));
				list2.Add(new Matrix3x4(in r8, in r9, in r10));
				list2.Add(new Matrix3x4(in r10, in r9, in r7));
			}
			list3 = list2;
			list2 = new List<Matrix3x4>();
		}
		list.AddRange(list3);
		List<Vector4> verts = new List<Vector4>();
		Dictionary<Vector4, int> vdict = new Dictionary<Vector4, int>();
		List<ushort> list4 = new List<ushort>();
		foreach (Matrix3x4 item3 in list)
		{
			list4.Add(addVert(item3.Row1));
			list4.Add(addVert(invert ? item3.Row3 : item3.Row2));
			list4.Add(addVert(invert ? item3.Row2 : item3.Row3));
		}
		return Create("ConeLight", verts.ToArray(), list4.ToArray());
		ushort addVert(Vector4 v)
		{
			if (vdict.TryGetValue(v, out var value))
			{
				return (ushort)value;
			}
			int count = verts.Count;
			verts.Add(v);
			vdict[v] = count;
			return (ushort)count;
		}
	}

	public static Shape CreateCube(bool signed = true, bool invert = false, float size = 1f, uint rgba = uint.MaxValue, Matrix3x4? matrix = null)
	{
		float num = (signed ? (0f - size) : 0f);
		Colour colour = Colour.FromRgba(rgba);
		ShapeVertex[] array = new ShapeVertex[24]
		{
			new ShapeVertex(new Vector4(num, num, num, 1f), new Vector3(0f, 0f, -1f), in colour, new Vector2(0f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(size, num, num, 1f), new Vector3(0f, 0f, -1f), in colour, new Vector2(1f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(num, size, num, 1f), new Vector3(0f, 0f, -1f), in colour, new Vector2(0f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(size, size, num, 1f), new Vector3(0f, 0f, -1f), in colour, new Vector2(1f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(num, num, size, 1f), new Vector3(0f, 0f, 1f), in colour, new Vector2(1f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(size, num, size, 1f), new Vector3(0f, 0f, 1f), in colour, new Vector2(0f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(num, size, size, 1f), new Vector3(0f, 0f, 1f), in colour, new Vector2(1f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(size, size, size, 1f), new Vector3(0f, 0f, 1f), in colour, new Vector2(0f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(num, num, num, 1f), new Vector3(0f, -1f, 0f), in colour, new Vector2(0f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(size, num, num, 1f), new Vector3(0f, -1f, 0f), in colour, new Vector2(1f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(num, num, size, 1f), new Vector3(0f, -1f, 0f), in colour, new Vector2(0f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(size, num, size, 1f), new Vector3(0f, -1f, 0f), in colour, new Vector2(1f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(num, size, num, 1f), new Vector3(0f, 1f, 0f), in colour, new Vector2(1f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(size, size, num, 1f), new Vector3(0f, 1f, 0f), in colour, new Vector2(0f, 1f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(num, size, size, 1f), new Vector3(0f, 1f, 0f), in colour, new Vector2(1f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(size, size, size, 1f), new Vector3(0f, 1f, 0f), in colour, new Vector2(0f, 0f), new Vector4(1f, 0f, 0f, 0f)),
			new ShapeVertex(new Vector4(num, num, num, 1f), new Vector3(-1f, 0f, 0f), in colour, new Vector2(0f, 0f), new Vector4(0f, 1f, 0f, 0f)),
			new ShapeVertex(new Vector4(num, size, num, 1f), new Vector3(-1f, 0f, 0f), in colour, new Vector2(1f, 0f), new Vector4(0f, 1f, 0f, 0f)),
			new ShapeVertex(new Vector4(num, num, size, 1f), new Vector3(-1f, 0f, 0f), in colour, new Vector2(0f, 1f), new Vector4(0f, 1f, 0f, 0f)),
			new ShapeVertex(new Vector4(num, size, size, 1f), new Vector3(-1f, 0f, 0f), in colour, new Vector2(1f, 1f), new Vector4(0f, 1f, 0f, 0f)),
			new ShapeVertex(new Vector4(size, num, num, 1f), new Vector3(1f, 0f, 0f), in colour, new Vector2(0f, 1f), new Vector4(0f, 1f, 0f, 0f)),
			new ShapeVertex(new Vector4(size, size, num, 1f), new Vector3(1f, 0f, 0f), in colour, new Vector2(1f, 1f), new Vector4(0f, 1f, 0f, 0f)),
			new ShapeVertex(new Vector4(size, num, size, 1f), new Vector3(1f, 0f, 0f), in colour, new Vector2(0f, 0f), new Vector4(0f, 1f, 0f, 0f)),
			new ShapeVertex(new Vector4(size, size, size, 1f), new Vector3(1f, 0f, 0f), in colour, new Vector2(1f, 0f), new Vector4(0f, 1f, 0f, 0f))
		};
		ushort[] inds = ((!invert) ? new ushort[36]
		{
			0, 2, 1, 1, 2, 3, 4, 5, 6, 5,
			7, 6, 8, 9, 10, 9, 11, 10, 12, 14,
			13, 13, 14, 15, 16, 18, 17, 17, 18, 19,
			20, 21, 22, 21, 23, 22
		} : new ushort[36]
		{
			0, 1, 2, 1, 3, 2, 4, 6, 5, 5,
			6, 7, 8, 10, 9, 9, 10, 11, 12, 13,
			14, 13, 15, 14, 16, 17, 18, 17, 19, 18,
			20, 22, 21, 21, 22, 23
		});
		if (matrix.HasValue)
		{
			TransformVertices(array, matrix.Value);
		}
		return Create("Cube", array, inds);
	}

	public static Shape CreateCylinder(int detail = 4, bool invert = false, float radius = 1f, float height = 0f, bool recenter = false, uint rgba = uint.MaxValue, Matrix3x4? matrix = null, float density = 0f)
	{
		Colour colour = Colour.FromRgba(rgba);
		List<ShapeVertex> list = new List<ShapeVertex>();
		List<MeshTriangle> list2 = new List<MeshTriangle>();
		float num = (recenter ? (height * 0.5f) : 0f);
		float y = num - height;
		float y2 = num;
		list.Add(new ShapeVertex(new Vector4(0f, y, 0f, 0f), new Vector3(0f, -1f, 0f), in colour));
		list.Add(new ShapeVertex(new Vector4(0f, y2, 0f, 1f), new Vector3(0f, 1f, 0f), in colour));
		int num2 = detail * 4;
		int num3 = num2 - 1;
		_ = 1f / (float)detail;
		float num4 = 1f / (float)num2;
		float num5 = (float)Math.PI * 2f;
		for (int i = 0; i < num2; i++)
		{
			float x = (float)i * num4 * num5;
			float num6 = MathF.Sin(x);
			float num7 = MathF.Cos(x);
			list.Add(new ShapeVertex(new Vector4(num6 * radius, y, num7 * radius, 0f), new Vector3(0f, -1f, 0f), in colour));
			list.Add(new ShapeVertex(new Vector4(num6 * radius, y, num7 * radius, 0f), new Vector3(num6, 0f, num7), in colour));
			list.Add(new ShapeVertex(new Vector4(num6 * radius, y2, num7 * radius, 1f), new Vector3(num6, 0f, num7), in colour));
			list.Add(new ShapeVertex(new Vector4(num6 * radius, y2, num7 * radius, 1f), new Vector3(0f, 1f, 0f), in colour));
		}
		for (int j = 0; j < num2; j++)
		{
			int num8 = 2 + j * 4;
			int i2 = num8 + 4;
			int num9 = num8 + 3;
			int i3 = num9 + 4;
			int num10 = num8 + 1;
			int num11 = num10 + 4;
			if (j == num3)
			{
				i2 = 2;
				i3 = 5;
				num11 = 3;
			}
			list2.Add(new MeshTriangle(0, i2, num8));
			list2.Add(new MeshTriangle(num10, num11, num10 + 1));
			list2.Add(new MeshTriangle(num10 + 1, num11, num11 + 1));
			list2.Add(new MeshTriangle(1, num9, i3));
		}
		ShapeVertex[] array = list.ToArray();
		ushort[] array2 = new ushort[list2.Count * 3];
		for (int k = 0; k < list2.Count; k++)
		{
			MeshTriangle meshTriangle = list2[k];
			int num12 = k * 3;
			array2[num12] = (ushort)meshTriangle.Index1;
			array2[num12 + 1] = (ushort)(invert ? meshTriangle.Index3 : meshTriangle.Index2);
			array2[num12 + 2] = (ushort)(invert ? meshTriangle.Index2 : meshTriangle.Index3);
		}
		if (matrix.HasValue)
		{
			TransformVertices(array, matrix.Value);
		}
		Shape shape = Create("Cylinder", array, array2);
		if (density != 0f)
		{
			Collider collider = new Collider(ColliderType.Cylinder);
			collider.PartSize = new Vector3(radius, height, 0f);
			collider.Mass = (float)Math.PI * radius * radius * height * density * 1000f;
			collider.PartTransform = (matrix.HasValue ? matrix.Value : Matrix3x4.Identity);
			collider.ComputeBodyInertia();
			shape.Collider = collider;
		}
		return shape;
	}

	public static Shape CreateCylinder2(int detail = 4, bool invert = false, float radius = 0.01f, float height = 1f, uint rgba = uint.MaxValue, Matrix3x4? matrix = null)
	{
		List<ShapeVertex> list = new List<ShapeVertex>();
		List<ushort> list2 = new List<ushort>();
		Colour colour = Colour.FromRgba(rgba);
		Vector3 zero = Vector3.Zero;
		Vector3 vector = new Vector3(0f, 0f, height);
		for (int i = 0; i < detail; i++)
		{
			float num = (float)i / (float)detail;
			float x = num * ((float)Math.PI * 2f);
			Vector3 normal = new Vector3(MathF.Sin(x), MathF.Cos(x), 0f);
			Vector4 tangent = new Vector4(Vector3.Cross(normal, Vector3.UnitZ), 0f);
			Vector3 vector2 = normal * radius;
			list.Add(new ShapeVertex(new Vector4(zero + vector2, 1f), in normal, in colour, new Vector2(num, 0f), in tangent));
			list.Add(new ShapeVertex(new Vector4(vector + vector2, 1f), in normal, in colour, new Vector2(num, 1f), in tangent));
			ushort num2 = (ushort)(i * 2);
			ushort num3 = (ushort)(num2 + 1);
			ushort num4 = (ushort)((i + 1) % detail * 2);
			ushort item = (ushort)(num4 + 1);
			list2.Add(num2);
			list2.Add(invert ? num4 : num3);
			list2.Add(invert ? num3 : num4);
			list2.Add(invert ? num3 : num4);
			list2.Add(invert ? num4 : num3);
			list2.Add(item);
		}
		Vector3 normal2 = -Vector3.UnitZ;
		int count = list.Count;
		int num5 = count + 1;
		list.Add(new ShapeVertex(new Vector4(zero, 1f), in normal2, in colour, Vector2.Zero, Vector4.UnitX));
		for (int j = 0; j < detail; j++)
		{
			ShapeVertex item2 = list[j * 2];
			Vector3 normal3 = item2.Normal;
			item2.Normal = normal2;
			item2.Texcoord = new Vector2(normal3.X, normal3.Y);
			item2.Tangent = Vector4.UnitX;
			list.Add(item2);
			ushort num6 = (ushort)(num5 + j);
			ushort num7 = (ushort)(num5 + (j + 1) % detail);
			list2.Add((ushort)count);
			list2.Add(invert ? num7 : num6);
			list2.Add(invert ? num6 : num7);
		}
		Vector3 normal4 = Vector3.UnitZ;
		int count2 = list.Count;
		int num8 = count2 + 1;
		list.Add(new ShapeVertex(new Vector4(vector, 1f), in normal4, in colour, Vector2.Zero, Vector4.UnitX));
		for (int k = 0; k < detail; k++)
		{
			ShapeVertex item3 = list[k * 2 + 1];
			Vector3 normal5 = item3.Normal;
			item3.Normal = normal4;
			item3.Texcoord = new Vector2(normal5.X, normal5.Y);
			item3.Tangent = Vector4.UnitX;
			list.Add(item3);
			ushort num9 = (ushort)(num8 + k);
			ushort num10 = (ushort)(num8 + (k + 1) % detail);
			list2.Add((ushort)count2);
			list2.Add(invert ? num9 : num10);
			list2.Add(invert ? num10 : num9);
		}
		ShapeVertex[] array = list.ToArray();
		if (matrix.HasValue)
		{
			TransformVertices(array, matrix.Value);
		}
		return Create("Arrow", array, list2.ToArray());
	}

	public static Shape CreatePipe(int detail = 4, bool endcaps = true, bool outside = true, bool inside = true, float outerRad = 1f, float innerRad = 0.5f, float height = 1f, uint rgba = uint.MaxValue, Matrix3x4? matrix = null, float mass = 0f)
	{
		Colour colour = Colour.FromRgba(rgba);
		List<ShapeVertex> list = new List<ShapeVertex>();
		List<MeshTriangle> list2 = new List<MeshTriangle>();
		float num = height * 0.5f;
		float y = num - height;
		float y2 = num;
		int num2 = detail * 4;
		int num3 = num2 - 1;
		float num4 = 1f / (float)num2;
		float num5 = (float)Math.PI * 2f;
		for (int i = 0; i < num2; i++)
		{
			float x = (float)i * num4 * num5;
			float num6 = MathF.Sin(x);
			float num7 = MathF.Cos(x);
			float x2 = num6 * outerRad;
			float x3 = num6 * innerRad;
			float z = num7 * outerRad;
			float z2 = num7 * innerRad;
			list.Add(new ShapeVertex(new Vector4(x2, y, z, 0f), new Vector3(0f, -1f, 0f), in colour));
			list.Add(new ShapeVertex(new Vector4(x2, y, z, 0f), new Vector3(num6, 0f, num7), in colour));
			list.Add(new ShapeVertex(new Vector4(x2, y2, z, 1f), new Vector3(num6, 0f, num7), in colour));
			list.Add(new ShapeVertex(new Vector4(x2, y2, z, 1f), new Vector3(0f, 1f, 0f), in colour));
			list.Add(new ShapeVertex(new Vector4(x3, y, z2, 0f), new Vector3(0f, -1f, 0f), in colour));
			list.Add(new ShapeVertex(new Vector4(x3, y, z2, 0f), new Vector3(0f - num6, 0f, 0f - num7), in colour));
			list.Add(new ShapeVertex(new Vector4(x3, y2, z2, 1f), new Vector3(0f - num6, 0f, 0f - num7), in colour));
			list.Add(new ShapeVertex(new Vector4(x3, y2, z2, 1f), new Vector3(0f, 1f, 0f), in colour));
		}
		if (inside)
		{
			for (int j = 0; j < num2; j++)
			{
				int num8 = j * 8;
				int num9 = ((j != num3) ? (num8 + 8) : 0);
				list2.Add(new MeshTriangle(num8 + 5, num8 + 6, num9 + 5));
				list2.Add(new MeshTriangle(num9 + 5, num8 + 6, num9 + 6));
			}
		}
		if (outside)
		{
			for (int k = 0; k < num2; k++)
			{
				int num10 = k * 8;
				int num11 = ((k != num3) ? (num10 + 8) : 0);
				list2.Add(new MeshTriangle(num10 + 1, num11 + 1, num10 + 2));
				list2.Add(new MeshTriangle(num10 + 2, num11 + 1, num11 + 2));
			}
		}
		if (endcaps)
		{
			for (int l = 0; l < num2; l++)
			{
				int num12 = l * 8;
				int num13 = ((l != num3) ? (num12 + 8) : 0);
				list2.Add(new MeshTriangle(num12, num12 + 4, num13));
				list2.Add(new MeshTriangle(num13, num12 + 4, num13 + 4));
			}
			for (int m = 0; m < num2; m++)
			{
				int num14 = m * 8;
				int num15 = ((m != num3) ? (num14 + 8) : 0);
				list2.Add(new MeshTriangle(num14 + 3, num15 + 3, num14 + 7));
				list2.Add(new MeshTriangle(num14 + 7, num15 + 3, num15 + 7));
			}
		}
		ShapeVertex[] array = list.ToArray();
		ushort[] array2 = new ushort[list2.Count * 3];
		bool flag = false;
		for (int n = 0; n < list2.Count; n++)
		{
			MeshTriangle meshTriangle = list2[n];
			int num16 = n * 3;
			array2[num16] = (ushort)meshTriangle.Index1;
			array2[num16 + 1] = (ushort)(flag ? meshTriangle.Index3 : meshTriangle.Index2);
			array2[num16 + 2] = (ushort)(flag ? meshTriangle.Index2 : meshTriangle.Index3);
		}
		if (matrix.HasValue)
		{
			TransformVertices(array, matrix.Value);
		}
		Shape shape = Create("Pipe", array, array2);
		if (mass != 0f)
		{
			Collider collider = new Collider(ColliderType.Cylinder);
			collider.PartSize = new Vector3(outerRad, height, 0f);
			collider.Mass = mass;
			collider.PartTransform = (matrix.HasValue ? matrix.Value : Matrix3x4.Identity);
			collider.ComputeBodyInertia();
			shape.Collider = collider;
		}
		return shape;
	}

	public static Shape CreateDisc(int segments = 30, bool invert = false, float radius = 1f)
	{
		List<ShapeVertex> list = new List<ShapeVertex>();
		List<ushort> list2 = new List<ushort>();
		list.Add(new ShapeVertex(Vector4.Zero, Vector3.UnitZ, new Vector2(0.5f, 0.5f), Vector4.UnitX));
		float num = (float)Math.PI * 2f / (float)segments;
		for (int i = 0; i < segments; i++)
		{
			float x = num * (float)i;
			float x2 = MathF.Sin(x);
			float y = MathF.Cos(x);
			list.Add(new ShapeVertex(new Vector4(x2, y, 0f, 1f) * radius, Vector3.UnitZ, new Vector2(x2, y) * 0.5f + new Vector2(0.5f), Vector4.UnitX));
		}
		for (int j = 0; j < segments; j++)
		{
			ushort num2 = (ushort)((j == 0) ? segments : j);
			ushort num3 = (ushort)(j + 1);
			list2.Add(0);
			list2.Add(invert ? num3 : num2);
			list2.Add(invert ? num2 : num3);
		}
		return Create("Disc", list.ToArray(), list2.ToArray());
	}

	public static Shape CreateQuad(bool signed = true, bool invert = false, float size = 1f)
	{
		float num = (signed ? (0f - size) : 0f);
		float z = (invert ? 1f : (-1f));
		float y = (signed ? 0f : 1f);
		float y2 = (signed ? 1f : 0f);
		ShapeVertex[] verts = new ShapeVertex[4]
		{
			new ShapeVertex(new Vector4(num, num, 0f, 1f), new Vector3(0f, 0f, z), new Vector2(0f, y2), Vector4.UnitX),
			new ShapeVertex(new Vector4(size, num, 0f, 1f), new Vector3(0f, 0f, z), new Vector2(1f, y2), Vector4.UnitX),
			new ShapeVertex(new Vector4(num, size, 0f, 1f), new Vector3(0f, 0f, z), new Vector2(0f, y), Vector4.UnitX),
			new ShapeVertex(new Vector4(size, size, 0f, 1f), new Vector3(0f, 0f, z), new Vector2(1f, y), Vector4.UnitX)
		};
		ushort[] inds = ((!invert) ? new ushort[6] { 0, 2, 1, 1, 2, 3 } : new ushort[6] { 0, 1, 2, 1, 3, 2 });
		return Create("Quad", verts, inds);
	}

	public static Shape CreateSphere(int detail = 4, bool invert = false, float radius = 1f, uint rgba = uint.MaxValue, float density = 0f)
	{
		Colour colour = Colour.FromRgba(rgba);
		List<Vector3> list = new List<Vector3>();
		Dictionary<Vector3, int> dictionary = new Dictionary<Vector3, int>();
		List<MeshTriangle> list2 = new List<MeshTriangle>();
		List<MeshTriangle> list3 = new List<MeshTriangle>();
		list.Add(new Vector3(-1f, 0f, 0f));
		list.Add(new Vector3(1f, 0f, 0f));
		list.Add(new Vector3(0f, -1f, 0f));
		list.Add(new Vector3(0f, 1f, 0f));
		list.Add(new Vector3(0f, 0f, -1f));
		list.Add(new Vector3(0f, 0f, 1f));
		list2.Add(new MeshTriangle(0, 4, 2));
		list2.Add(new MeshTriangle(4, 1, 2));
		list2.Add(new MeshTriangle(1, 5, 2));
		list2.Add(new MeshTriangle(5, 0, 2));
		list2.Add(new MeshTriangle(4, 0, 3));
		list2.Add(new MeshTriangle(1, 4, 3));
		list2.Add(new MeshTriangle(5, 1, 3));
		list2.Add(new MeshTriangle(0, 5, 3));
		for (int i = 0; i < list.Count; i++)
		{
			dictionary[list[i]] = i;
		}
		for (int j = 0; j < detail; j++)
		{
			list3.Clear();
			foreach (MeshTriangle item in list2)
			{
				Vector3 vector = list[item.Index1];
				Vector3 vector2 = list[item.Index2];
				Vector3 vector3 = list[item.Index3];
				Vector3 vector4 = Vector3.Normalize(vector + vector2);
				Vector3 vector5 = Vector3.Normalize(vector2 + vector3);
				Vector3 vector6 = Vector3.Normalize(vector3 + vector);
				if (!dictionary.TryGetValue(vector4, out var value))
				{
					value = list.Count;
					list.Add(vector4);
					dictionary[vector4] = value;
				}
				if (!dictionary.TryGetValue(vector5, out var value2))
				{
					value2 = list.Count;
					list.Add(vector5);
					dictionary[vector5] = value2;
				}
				if (!dictionary.TryGetValue(vector6, out var value3))
				{
					value3 = list.Count;
					list.Add(vector6);
					dictionary[vector6] = value3;
				}
				list3.Add(new MeshTriangle(item.Index1, value, value3));
				list3.Add(new MeshTriangle(item.Index2, value2, value));
				list3.Add(new MeshTriangle(item.Index3, value3, value2));
				list3.Add(new MeshTriangle(value, value2, value3));
			}
			List<MeshTriangle> list4 = list2;
			list2 = list3;
			list3 = list4;
		}
		ShapeVertex[] array = new ShapeVertex[list.Count];
		for (int k = 0; k < list.Count; k++)
		{
			Vector3 normal = list[k];
			array[k] = new ShapeVertex(new Vector4(normal * radius, 1f), in normal, in colour);
		}
		ushort[] array2 = new ushort[list2.Count * 3];
		for (int l = 0; l < list2.Count; l++)
		{
			MeshTriangle meshTriangle = list2[l];
			int num = l * 3;
			array2[num] = (ushort)meshTriangle.Index1;
			array2[num + 1] = (ushort)(invert ? meshTriangle.Index3 : meshTriangle.Index2);
			array2[num + 2] = (ushort)(invert ? meshTriangle.Index2 : meshTriangle.Index3);
		}
		Shape shape = Create("Sphere", array, array2);
		if (density != 0f)
		{
			Collider collider = new Collider(ColliderType.Sphere);
			collider.PartSize = new Vector3(radius, 0f, 0f);
			collider.Mass = 4.1887903f * radius * radius * radius * density * 1000f;
			collider.ComputeBodyInertia();
			shape.Collider = collider;
		}
		return shape;
	}

	public static Shape CreateSphereHalf(int detail = 4, bool invert = false, float radius = 1f, uint rgba = uint.MaxValue)
	{
		Colour colour = Colour.FromRgba(rgba);
		List<Matrix3x4> list = new List<Matrix3x4>();
		List<Matrix3x4> list2 = new List<Matrix3x4>
		{
			new Matrix3x4(new Vector4(0f, 0f, 1f, 1f), new Vector4(0f, -1f, 0f, 1f), new Vector4(-1f, 0f, 0f, 1f)),
			new Matrix3x4(new Vector4(0f, 0f, 1f, 1f), new Vector4(-1f, 0f, 0f, 1f), new Vector4(0f, 1f, 0f, 1f)),
			new Matrix3x4(new Vector4(0f, 0f, 1f, 1f), new Vector4(0f, 1f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f)),
			new Matrix3x4(new Vector4(0f, 0f, 1f, 1f), new Vector4(1f, 0f, 0f, 1f), new Vector4(0f, -1f, 0f, 1f))
		};
		for (int i = 0; i < detail; i++)
		{
			foreach (Matrix3x4 item2 in list2)
			{
				Vector4 r = item2.Row1;
				Vector4 r2 = item2.Row2;
				Vector4 r3 = item2.Row3;
				Vector4 r4 = new Vector4(Vector3.Normalize((r + r2).XYZ() * 0.5f), 1f);
				Vector4 r5 = new Vector4(Vector3.Normalize((r2 + r3).XYZ() * 0.5f), 1f);
				Vector4 r6 = new Vector4(Vector3.Normalize((r3 + r).XYZ() * 0.5f), 1f);
				list.Add(new Matrix3x4(in r, in r4, in r6));
				list.Add(new Matrix3x4(in r4, in r2, in r5));
				list.Add(new Matrix3x4(in r4, in r5, in r6));
				list.Add(new Matrix3x4(in r6, in r5, in r3));
			}
			list2 = list;
			list = new List<Matrix3x4>();
		}
		List<ShapeVertex> verts = new List<ShapeVertex>();
		Dictionary<Vector4, int> vdict = new Dictionary<Vector4, int>();
		List<ushort> list3 = new List<ushort>();
		foreach (Matrix3x4 item3 in list2)
		{
			list3.Add(addVert(item3.Row1));
			list3.Add(addVert(invert ? item3.Row3 : item3.Row2));
			list3.Add(addVert(invert ? item3.Row2 : item3.Row3));
		}
		return Create("SphereHalf", verts.ToArray(), list3.ToArray());
		ushort addVert(Vector4 v)
		{
			if (vdict.TryGetValue(v, out var value))
			{
				return (ushort)value;
			}
			int count = verts.Count;
			Vector3 vector = v.XYZ();
			ShapeVertex item = new ShapeVertex
			{
				Position = new Vector4(vector * radius, 1f),
				Normal = vector,
				Colour = colour,
				Texcoord = Vector2.Zero,
				Tangent = Vector4.UnitX
			};
			verts.Add(item);
			vdict[v] = count;
			return (ushort)count;
		}
	}

	public static Shape CreateTorus(int segments1 = 50, int segments2 = 30, bool invert = false, float radius1 = 1f, float radius2 = 0.5f, uint rgba = uint.MaxValue, Matrix3x4? matrix = null)
	{
		int num = segments1 * segments2;
		int num2 = num * 6;
		Colour colour = Colour.FromRgba(rgba);
		ShapeVertex[] array = new ShapeVertex[num];
		ushort[] array2 = new ushort[num2];
		for (int i = 0; i < segments1; i++)
		{
			float num3 = (float)i / (float)segments1;
			float x = num3 * ((float)Math.PI * 2f);
			Vector3 vector = new Vector3(MathF.Sin(x), MathF.Cos(x), 0f);
			Vector3 vector2 = vector * radius1;
			Vector3 value = Vector3.Cross(vector, Vector3.UnitZ);
			int num4 = i * segments2;
			for (int j = 0; j < segments2; j++)
			{
				int num5 = num4 + j;
				int num6 = num5 * 6;
				float num7 = (float)j / (float)segments2;
				float x2 = num7 * ((float)Math.PI * 2f);
				Vector3 vector3 = new Vector3(MathF.Sin(x2), MathF.Cos(x2), 0f);
				Vector3 vector4 = vector * vector3.X + Vector3.UnitZ * vector3.Y;
				Vector3 value2 = vector2 + vector4 * radius2;
				array[num5].Position = new Vector4(value2, 1f);
				array[num5].Normal = Vector3.Normalize(vector4);
				array[num5].Colour = colour;
				array[num5].Texcoord = new Vector2(num3, num7);
				array[num5].Tangent = new Vector4(value, 0f);
				ushort num8 = (ushort)num5;
				ushort num9 = (ushort)(num4 + (j + 1) % segments2);
				ushort num10 = (ushort)((num8 + segments2) % num);
				ushort num11 = (ushort)((num9 + segments2) % num);
				array2[num6] = num8;
				array2[num6 + 1] = (invert ? num9 : num10);
				array2[num6 + 2] = (invert ? num10 : num9);
				array2[num6 + 3] = (invert ? num10 : num9);
				array2[num6 + 4] = (invert ? num9 : num10);
				array2[num6 + 5] = num11;
			}
		}
		if (matrix.HasValue)
		{
			TransformVertices(array, matrix.Value);
		}
		return Create("Torus", array, array2);
	}

	public static Shape CreateArrow(int linedetail = 4, int headdetail = 4, bool invert = false, float length = 1f, float lineradius = 0.01f, float headlength = 0.1f, float headradius = 0.25f, uint rgba = uint.MaxValue, Matrix3x4? matrix = null)
	{
		List<ShapeVertex> list = new List<ShapeVertex>();
		List<ushort> list2 = new List<ushort>();
		Colour colour = Colour.FromRgba(rgba);
		float num = 0.0001f;
		bool flag = false;
		Vector3 zero = Vector3.Zero;
		Vector3 vector = new Vector3(0f, 0f, length - headlength);
		for (int i = 0; i < linedetail; i++)
		{
			float num2 = (float)i / (float)linedetail;
			float x = num2 * ((float)Math.PI * 2f);
			Vector3 normal = new Vector3(MathF.Sin(x), MathF.Cos(x), 0f);
			Vector4 tangent = new Vector4(Vector3.Cross(normal, Vector3.UnitZ), 0f);
			Vector3 vector2 = normal * lineradius;
			list.Add(new ShapeVertex(new Vector4(zero + vector2, 1f), in normal, in colour, new Vector2(num2, 0f), in tangent));
			list.Add(new ShapeVertex(new Vector4(vector + vector2, 1f), in normal, in colour, new Vector2(num2, 1f), in tangent));
			ushort num3 = (ushort)(i * 2);
			ushort num4 = (ushort)(num3 + 1);
			ushort num5 = (ushort)((i + 1) % linedetail * 2);
			ushort item = (ushort)(num5 + 1);
			list2.Add(num3);
			list2.Add(invert ? num5 : num4);
			list2.Add(invert ? num4 : num5);
			list2.Add(invert ? num4 : num5);
			list2.Add(invert ? num5 : num4);
			list2.Add(item);
		}
		Vector3 normal2 = -Vector3.UnitZ;
		int count = list.Count;
		int num6 = count + 1;
		list.Add(new ShapeVertex(new Vector4(zero, 1f), in normal2, in colour, Vector2.Zero, Vector4.UnitX));
		for (int j = 0; j < linedetail; j++)
		{
			ShapeVertex item2 = list[j * 2];
			Vector3 normal3 = item2.Normal;
			item2.Normal = normal2;
			item2.Texcoord = new Vector2(normal3.X, normal3.Y);
			item2.Tangent = Vector4.UnitX;
			list.Add(item2);
			ushort num7 = (ushort)(num6 + j);
			ushort num8 = (ushort)(num6 + (j + 1) % linedetail);
			list2.Add((ushort)count);
			list2.Add(invert ? num8 : num7);
			list2.Add(invert ? num7 : num8);
		}
		int count2 = list.Count;
		int num9 = count2 + 1;
		list.Add(new ShapeVertex(new Vector4(vector, 1f), in normal2, in colour, Vector2.Zero, Vector4.UnitX));
		for (int k = 0; k < headdetail; k++)
		{
			float x2 = (float)k / (float)headdetail * ((float)Math.PI * 2f);
			Vector3 vector3 = new Vector3(MathF.Sin(x2), MathF.Cos(x2), 0f);
			Vector3 vector4 = vector3 * headradius;
			list.Add(new ShapeVertex(new Vector4(vector + vector4, 1f), in normal2, in colour, new Vector2(vector3.X, vector3.Y), Vector4.UnitX));
			ushort num10 = (ushort)(num9 + k);
			ushort num11 = (ushort)(num9 + (k + 1) % headdetail);
			list2.Add((ushort)count2);
			list2.Add(invert ? num11 : num10);
			list2.Add(invert ? num10 : num11);
		}
		int count3 = list.Count;
		Vector3 vector5 = new Vector3(0f, 0f, length);
		Vector3 vector6 = new Vector3(0f, 0f, length - headlength * num);
		int num12 = Math.Max(headdetail / 4, 1);
		int num13 = num12 + 1;
		for (int l = 0; l < headdetail; l++)
		{
			float x3 = (float)l / (float)headdetail;
			Vector3 vector7 = new Vector3(list[num9 + l].Texcoord, 0f);
			Vector3 vector8 = vector7 * headradius;
			Vector3 vector9 = vector8 * num;
			Vector3 vector10 = Vector3.Normalize(vector5 - (vector + vector8));
			Vector3 vector11 = Vector3.Normalize(Vector3.Cross(vector7, Vector3.UnitZ));
			Vector3 normal4 = Vector3.Normalize(Vector3.Cross(vector10, vector11));
			Vector3 value = vector + vector8;
			Vector3 value2 = vector6 + vector9;
			Vector2 value3 = new Vector2(x3, 0f);
			Vector2 value4 = new Vector2(x3, 1f);
			for (int m = 0; m < num13; m++)
			{
				float amount = MathF.Pow((float)m / (float)num12, 0.333f);
				Vector3 value5 = Vector3.Lerp(value, value2, amount);
				Vector2 texcoord = Vector2.Lerp(value3, value4, amount);
				list.Add(new ShapeVertex(new Vector4(value5, 1f), in normal4, in colour, in texcoord, new Vector4(vector11, 0f)));
			}
			int num14 = count3 + l * num13;
			int num15 = count3 + (l + 1) % headdetail * num13;
			for (int n = 0; n < num12; n++)
			{
				ushort num16 = (ushort)(num14 + n);
				ushort num17 = (ushort)(num15 + n);
				ushort num18 = (ushort)(num16 + 1);
				ushort item3 = (ushort)(num17 + 1);
				list2.Add(num16);
				list2.Add(invert ? num17 : num18);
				list2.Add(invert ? num18 : num17);
				list2.Add(invert ? num18 : num17);
				list2.Add(invert ? num17 : num18);
				list2.Add(item3);
			}
		}
		if (flag)
		{
			ushort item4 = (ushort)list.Count;
			list.Add(new ShapeVertex(new Vector4(vector5, 1f), Vector3.UnitZ, in colour, Vector2.Zero, Vector4.UnitX));
			for (int num19 = 0; num19 < headdetail; num19++)
			{
				ushort num20 = (ushort)(count3 + num19 * num13 + num12);
				ushort num21 = (ushort)(count3 + (num19 + 1) % headdetail * num13 + num12);
				list2.Add(item4);
				list2.Add(invert ? num20 : num21);
				list2.Add(invert ? num21 : num20);
			}
		}
		ShapeVertex[] array = list.ToArray();
		if (matrix.HasValue)
		{
			TransformVertices(array, matrix.Value);
		}
		return Create("Arrow", array, list2.ToArray());
	}

	public static Shape CreateTriPrism(Vector3 size, bool invert = false, uint rgba = uint.MaxValue, Matrix3x4? matrix = null)
	{
		List<ShapeVertex> list = new List<ShapeVertex>();
		List<ushort> list2 = new List<ushort>();
		Colour colour = Colour.FromRgba(rgba);
		float x = size.X;
		float y = size.Y;
		float z = size.Z;
		Vector3 normal = Vector3.UnitZ;
		Vector3 normal2 = -normal;
		Vector3 normal3 = -Vector3.UnitX;
		Vector3 normal4 = -Vector3.UnitY;
		Vector4 tangent = Vector4.UnitX;
		Vector4 tangent2 = new Vector4(Vector3.Normalize(new Vector3(0f, y, 0f) - new Vector3(x, 0f, 0f)), 0f);
		Vector3 normal5 = Vector3.Normalize(Vector3.Cross(tangent2.XYZ(), Vector3.UnitZ));
		list.Add(new ShapeVertex(new Vector4(0f, 0f, 0f, 1f), in normal2, in colour, new Vector2(0f, 0f), in tangent));
		list.Add(new ShapeVertex(new Vector4(x, 0f, 0f, 1f), in normal2, in colour, new Vector2(1f, 0f), in tangent));
		list.Add(new ShapeVertex(new Vector4(0f, y, 0f, 1f), in normal2, in colour, new Vector2(0f, 1f), in tangent));
		list.Add(new ShapeVertex(new Vector4(0f, 0f, z, 1f), in normal, in colour, new Vector2(0f, 0f), in tangent));
		list.Add(new ShapeVertex(new Vector4(x, 0f, z, 1f), in normal, in colour, new Vector2(1f, 0f), in tangent));
		list.Add(new ShapeVertex(new Vector4(0f, y, z, 1f), in normal, in colour, new Vector2(0f, 1f), in tangent));
		list.Add(new ShapeVertex(new Vector4(0f, 0f, 0f, 1f), in normal4, in colour, new Vector2(0f, 0f), in tangent));
		list.Add(new ShapeVertex(new Vector4(x, 0f, 0f, 1f), in normal4, in colour, new Vector2(1f, 0f), in tangent));
		list.Add(new ShapeVertex(new Vector4(0f, 0f, z, 1f), in normal4, in colour, new Vector2(0f, 1f), in tangent));
		list.Add(new ShapeVertex(new Vector4(x, 0f, z, 1f), in normal4, in colour, new Vector2(1f, 1f), in tangent));
		list.Add(new ShapeVertex(new Vector4(0f, 0f, 0f, 1f), in normal3, in colour, new Vector2(0f, 0f), in tangent));
		list.Add(new ShapeVertex(new Vector4(0f, y, 0f, 1f), in normal3, in colour, new Vector2(1f, 0f), in tangent));
		list.Add(new ShapeVertex(new Vector4(0f, 0f, z, 1f), in normal3, in colour, new Vector2(0f, 1f), in tangent));
		list.Add(new ShapeVertex(new Vector4(0f, y, z, 1f), in normal3, in colour, new Vector2(1f, 1f), in tangent));
		list.Add(new ShapeVertex(new Vector4(x, 0f, 0f, 1f), in normal5, in colour, new Vector2(0f, 0f), in tangent2));
		list.Add(new ShapeVertex(new Vector4(0f, y, 0f, 1f), in normal5, in colour, new Vector2(1f, 0f), in tangent2));
		list.Add(new ShapeVertex(new Vector4(x, 0f, z, 1f), in normal5, in colour, new Vector2(0f, 1f), in tangent2));
		list.Add(new ShapeVertex(new Vector4(0f, y, z, 1f), in normal5, in colour, new Vector2(1f, 1f), in tangent2));
		list2.Add(0);
		list2.Add((ushort)(invert ? 1u : 2u));
		list2.Add((ushort)((!invert) ? 1u : 2u));
		list2.Add(3);
		list2.Add((ushort)(invert ? 5u : 4u));
		list2.Add((ushort)(invert ? 4u : 5u));
		list2.Add(6);
		list2.Add((ushort)(invert ? 8u : 7u));
		list2.Add((ushort)(invert ? 7u : 8u));
		list2.Add(9);
		list2.Add((ushort)(invert ? 7u : 8u));
		list2.Add((ushort)(invert ? 8u : 7u));
		list2.Add(10);
		list2.Add((ushort)(invert ? 11u : 12u));
		list2.Add((ushort)(invert ? 12u : 11u));
		list2.Add(13);
		list2.Add((ushort)(invert ? 12u : 11u));
		list2.Add((ushort)(invert ? 11u : 12u));
		list2.Add(14);
		list2.Add((ushort)(invert ? 16u : 15u));
		list2.Add((ushort)(invert ? 15u : 16u));
		list2.Add(17);
		list2.Add((ushort)(invert ? 15u : 16u));
		list2.Add((ushort)(invert ? 16u : 15u));
		ShapeVertex[] array = list.ToArray();
		if (matrix.HasValue)
		{
			TransformVertices(array, matrix.Value);
		}
		return Create("TriPrism", array, list2.ToArray());
	}

	public static Shape CreateOctahedron(Vector3 sizep, Vector3 sizen, uint rgba = uint.MaxValue, Matrix3x4? matrix = null)
	{
		List<ShapeVertex> list = new List<ShapeVertex>();
		List<ushort> list2 = new List<ushort>();
		Colour colour = Colour.FromRgba(rgba);
		Vector3 vector = new Vector3(sizep.X, 0f, 0f);
		Vector3 vector2 = new Vector3(0f, sizep.Y, 0f);
		Vector3 vector3 = new Vector3(0f, 0f, sizep.Z);
		Vector3 vector4 = new Vector3(0f - sizen.X, 0f, 0f);
		Vector3 vector5 = new Vector3(0f, 0f - sizen.Y, 0f);
		Vector3 vector6 = new Vector3(0f, 0f, 0f - sizen.Z);
		Vector3 normal = Vector3.Normalize(Vector3.Cross(vector2 - vector, vector3 - vector));
		Vector3 normal2 = Vector3.Normalize(Vector3.Cross(vector6 - vector, vector2 - vector));
		Vector3 normal3 = Vector3.Normalize(Vector3.Cross(vector3 - vector, vector5 - vector));
		Vector3 normal4 = Vector3.Normalize(Vector3.Cross(vector5 - vector, vector6 - vector));
		Vector3 normal5 = Vector3.Normalize(Vector3.Cross(vector3 - vector4, vector2 - vector4));
		Vector3 normal6 = Vector3.Normalize(Vector3.Cross(vector2 - vector4, vector6 - vector4));
		Vector3 normal7 = Vector3.Normalize(Vector3.Cross(vector5 - vector4, vector3 - vector4));
		Vector3 normal8 = Vector3.Normalize(Vector3.Cross(vector6 - vector4, vector5 - vector4));
		list.Add(new ShapeVertex(new Vector4(vector, 1f), in normal, in colour));
		list2.Add(0);
		list.Add(new ShapeVertex(new Vector4(vector2, 1f), in normal, in colour));
		list2.Add(1);
		list.Add(new ShapeVertex(new Vector4(vector3, 1f), in normal, in colour));
		list2.Add(2);
		list.Add(new ShapeVertex(new Vector4(vector, 1f), in normal2, in colour));
		list2.Add(3);
		list.Add(new ShapeVertex(new Vector4(vector6, 1f), in normal2, in colour));
		list2.Add(4);
		list.Add(new ShapeVertex(new Vector4(vector2, 1f), in normal2, in colour));
		list2.Add(5);
		list.Add(new ShapeVertex(new Vector4(vector, 1f), in normal3, in colour));
		list2.Add(6);
		list.Add(new ShapeVertex(new Vector4(vector3, 1f), in normal3, in colour));
		list2.Add(7);
		list.Add(new ShapeVertex(new Vector4(vector5, 1f), in normal3, in colour));
		list2.Add(8);
		list.Add(new ShapeVertex(new Vector4(vector, 1f), in normal4, in colour));
		list2.Add(9);
		list.Add(new ShapeVertex(new Vector4(vector5, 1f), in normal4, in colour));
		list2.Add(10);
		list.Add(new ShapeVertex(new Vector4(vector6, 1f), in normal4, in colour));
		list2.Add(11);
		list.Add(new ShapeVertex(new Vector4(vector4, 1f), in normal5, in colour));
		list2.Add(12);
		list.Add(new ShapeVertex(new Vector4(vector3, 1f), in normal5, in colour));
		list2.Add(13);
		list.Add(new ShapeVertex(new Vector4(vector2, 1f), in normal5, in colour));
		list2.Add(14);
		list.Add(new ShapeVertex(new Vector4(vector4, 1f), in normal6, in colour));
		list2.Add(15);
		list.Add(new ShapeVertex(new Vector4(vector2, 1f), in normal6, in colour));
		list2.Add(16);
		list.Add(new ShapeVertex(new Vector4(vector6, 1f), in normal6, in colour));
		list2.Add(17);
		list.Add(new ShapeVertex(new Vector4(vector4, 1f), in normal7, in colour));
		list2.Add(18);
		list.Add(new ShapeVertex(new Vector4(vector5, 1f), in normal7, in colour));
		list2.Add(19);
		list.Add(new ShapeVertex(new Vector4(vector3, 1f), in normal7, in colour));
		list2.Add(20);
		list.Add(new ShapeVertex(new Vector4(vector4, 1f), in normal8, in colour));
		list2.Add(21);
		list.Add(new ShapeVertex(new Vector4(vector6, 1f), in normal8, in colour));
		list2.Add(22);
		list.Add(new ShapeVertex(new Vector4(vector5, 1f), in normal8, in colour));
		list2.Add(23);
		ShapeVertex[] array = list.ToArray();
		if (matrix.HasValue)
		{
			TransformVertices(array, matrix.Value);
		}
		return Create("Octahedron", array, list2.ToArray());
	}

	public static Shape CreateFromPatches(string name, ShapePatch[] patches, float detail = 1f, float scale = 1f, float density = 1f, Matrix3x4? matrix = null)
	{
		Model model = ShapeBuilder.CreateModelFromPatches(patches, name, detail, scale, matrix);
		if (model == null)
		{
			return null;
		}
		if (model.Meshes == null)
		{
			return null;
		}
		if (model.Meshes.Length == 0)
		{
			return null;
		}
		if (!(model.Meshes[0] is Shape shape))
		{
			return null;
		}
		if (density != 0f)
		{
			Model model2 = ShapeBuilder.CreateModelFromPatches(patches, name, 0.01f, scale, matrix);
			Collider collider = new Collider(ColliderType.ConvexHull)
			{
				Name = name,
				PartMesh = model2.Meshes[0]
			};
			Vector3 size = (collider.PartSize = collider.PartMesh.BoundingBox.Size);
			collider.Mass = size.X * size.Y * size.Z * density * 1000f;
			collider.ComputeBasicBodyInertia(ColliderType.Box, size);
			collider.ConvexAutoOffset = true;
			shape.Collider = collider;
		}
		return shape;
	}

	public static Piece CreateLineListPiece(ShapeVertex[] verts, string name = "LineList", float lodDist = 10000f, bool noDepth = true)
	{
		Shape shape = Create(name, verts, null, MeshTopology.LineList);
		if (noDepth)
		{
			shape.ShaderState = ShaderState.SolidNoDepth;
		}
		return new Piece(name, lodDist, shape)
		{
			ImmediateLoad = true
		};
	}

	public static Shape Combine(params Shape[] shapes)
	{
		if (shapes == null)
		{
			return null;
		}
		if (shapes.Length == 0)
		{
			return null;
		}
		int num = 0;
		int num2 = 0;
		Shape[] array = shapes;
		foreach (Shape shape in array)
		{
			if (shape.VertexData != null && shape.Indices != null)
			{
				num += shape.VertexCount;
				num2 += shape.Indices.Length;
			}
		}
		if (num > 65536)
		{
			throw new Exception("Too many vertices to combine shapes. Consider using ShapeBuilder instead!");
		}
		Shape shape2 = new Shape();
		int vertexStride = shape2.VertexStride;
		byte[] array2 = new byte[num * vertexStride];
		ushort[] array3 = new ushort[num2];
		int num3 = 0;
		int num4 = 0;
		int num5 = 0;
		array = shapes;
		foreach (Shape shape3 in array)
		{
			if (shape3.VertexData != null && shape3.Indices != null)
			{
				int num6 = shape3.VertexCount * vertexStride;
				Buffer.BlockCopy(shape3.VertexData, 0, array2, num3, num6);
				num3 += num6;
				ushort[] indices = shape3.Indices;
				for (int j = 0; j < indices.Length; j++)
				{
					array3[num4] = (ushort)(indices[j] + num5);
					num4++;
				}
				num5 += shape3.VertexCount;
			}
		}
		shape2.VertexData = array2;
		shape2.VertexCount = num;
		shape2.Indices = array3;
		return shape2;
	}

	public static Shape Transform(Shape shape, Matrix3x4 m, bool copy = false)
	{
		if (shape == null)
		{
			return null;
		}
		if (shape.Indices == null)
		{
			return null;
		}
		if (shape.VertexData == null)
		{
			return null;
		}
		ShapeVertex[] array = BufferUtil.ReadArray<ShapeVertex>(shape.VertexData, 0, shape.VertexCount);
		TransformVertices(array, m);
		Shape shape2 = (copy ? new Shape() : shape);
		shape2.SetVertices(array);
		if (copy)
		{
			ushort[] array2 = new ushort[shape.Indices.Length];
			Array.Copy(shape.Indices, array2, shape.Indices.Length);
			shape2.SetIndices(array2);
		}
		return shape2;
	}

	public static Matrix3x4? GetShapeTransform(in Vector3 position, in Vector3 rotationEuler)
	{
		Matrix3x4? result = null;
		if (rotationEuler != Vector3.Zero)
		{
			result = Matrix3x4.CreateTransform(in position, QuaternionExt.CreateFromEulerAnglesDeg(in rotationEuler));
		}
		else if (position != Vector3.Zero)
		{
			result = Matrix3x4.CreateTranslation(in position);
		}
		return result;
	}

	public static void TransformVertices(ShapeVertex[] varr, Matrix3x4 m)
	{
		int num = varr.Length;
		for (int i = 0; i < num; i++)
		{
			Vector3 v = varr[i].Position.XYZ();
			float w = varr[i].Position.W;
			Vector3 v2 = varr[i].Normal;
			Vector4 tangent = varr[i].Tangent;
			varr[i].Position = new Vector4(m.Transform(in v), w);
			varr[i].Normal = m.RotateNormal(in v2);
			varr[i].Tangent = new Vector4(m.RotateNormal(tangent.XYZ()), tangent.W);
		}
	}
}
