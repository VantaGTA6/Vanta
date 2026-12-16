using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class Geometry : MetaNode
{
	public string Name;

	public GeometryShape[] Shapes;

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("Name");
		Shapes = reader.ReadNodeArray<GeometryShape>("Shapes");
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("Name", Name);
		writer.WriteNodeArray("Shapes", Shapes);
	}

	public static Piece Instantiate(string name, float detail = 1f, float scale = 1f, float density = 1f, Matrix3x4? matrix = null)
	{
		return Instantiate(default(ContentInstParams), name, detail, scale, density, matrix);
	}

	public static Piece Instantiate(in ContentInstParams instParams, string name, float detail = 1f, float scale = 1f, float density = 1f, Matrix3x4? matrix = null)
	{
		if (string.IsNullOrEmpty(name))
		{
			return null;
		}
		return (ContentManager.Get<GeometryPack>("Geometry/" + name + ".cxgx", cached: true, in instParams)?.Geometry)?.Instantiate(in instParams, detail, scale, density, matrix);
	}

	public Piece Instantiate(in ContentInstParams instParams, float detail, float scale, float density, Matrix3x4? matrix = null)
	{
		GeometryShape[] shapes = Shapes;
		if (shapes == null)
		{
			return null;
		}
		List<Mesh> list = new List<Mesh>();
		Collider collider = null;
		foreach (GeometryShape geometryShape in shapes)
		{
			string name = geometryShape.Name;
			float scale2 = geometryShape.Scale * scale;
			ShapePatch[] shapePatches = geometryShape.GetShapePatches();
			Model model = ShapeBuilder.CreateModelFromPatches(shapePatches, name, detail, scale2, matrix);
			if (model.Meshes == null)
			{
				continue;
			}
			Mesh[] meshes = model.Meshes;
			foreach (Mesh mesh in meshes)
			{
				if (mesh != null)
				{
					geometryShape.Material?.Instantiate(mesh, in instParams);
					list.Add(mesh);
				}
			}
			GeometryShape.ColliderDef collider2 = geometryShape.Collider;
			if (collider2 != null)
			{
				float num = collider2.Density * density;
				if (num != 0f)
				{
					Model model2 = ShapeBuilder.CreateModelFromPatches(shapePatches, name, collider2.Detail, scale2, matrix);
					Collider collider3 = new Collider(collider2.Type)
					{
						Name = name,
						PartMesh = model2.Meshes[0]
					};
					Vector3 size = (collider3.PartSize = collider3.PartMesh.BoundingBox.Size);
					collider3.Mass = size.X * size.Y * size.Z * num * 1000f;
					collider3.ComputeBasicBodyInertia(ColliderType.Box, size);
					collider3.ConvexAutoOffset = true;
					collider = collider3;
				}
			}
		}
		float lodDist = 10000f;
		return new Piece(Name, lodDist, list.ToArray())
		{
			Collider = collider
		};
	}

	public override string ToString()
	{
		return Name ?? base.ToString();
	}
}
