using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Editor;

public class BuildDrawingOverlay : Entity
{
	private BuildDrawNode Drawing;

	private List<Entity> PointEntities = new List<Entity>();

	private static Piece PointPiece = CreateSquarePiece(0.005f, new Colour(0f, 0f, 0f, 0.75f));

	private static Colour MainLineColour = new Colour(0f, 0f, 0f, 1f);

	private static Colour EndLineColour = new Colour(0f, 0f, 0f, 0.02f);

	private static Colour InvalidLineColour = new Colour(0.75f, 0f, 0f, 1f);

	private static Colour InvalidEndLineColour = new Colour(0.75f, 0f, 0f, 0.02f);

	public BuildDrawingOverlay()
	{
		Name = "BuildDrawingOverlay";
	}

	public void SetDrawing(BuildDrawNode d)
	{
		Drawing = d;
		BuildPiece();
	}

	public void DrawPointEntities(BuildSystem bs, in Vector3 eyePoint)
	{
		BuildDrawShape[] array = Drawing?.Shapes;
		if (array == null)
		{
			return;
		}
		int num = 0;
		for (int i = 0; i < array.Length; i++)
		{
			BuildDrawPoint[] array2 = array[i]?.Points;
			if (array2 == null)
			{
				continue;
			}
			foreach (BuildDrawPoint buildDrawPoint in array2)
			{
				if (buildDrawPoint != null)
				{
					if (num >= PointEntities.Count)
					{
						PointEntities.Add(new Entity
						{
							Name = "DrawingPoint",
							Piece = PointPiece
						});
					}
					Entity entity = PointEntities[num];
					Vector3 b = buildDrawPoint.Position;
					float value = (b - eyePoint).Length();
					entity.SetTransform(Position + Orientation.Multiply(in b), Orientation, new Vector3(value));
					bs.DrawOverlay(entity);
					num++;
				}
			}
		}
	}

	private void BuildPiece()
	{
		BuildDrawShape[] array = Drawing?.Shapes;
		List<ShapeVertex> list = new List<ShapeVertex>();
		if (array != null)
		{
			foreach (BuildDrawShape buildDrawShape in array)
			{
				BuildDrawPoint[] array2 = buildDrawShape?.Points;
				if (array2 == null)
				{
					continue;
				}
				for (int j = 0; j < array2.Length; j++)
				{
					BuildDrawPoint buildDrawPoint = array2[j];
					if (buildDrawPoint != null)
					{
						int num = j + 1;
						if (num >= array2.Length)
						{
							num = 0;
						}
						BuildDrawPoint buildDrawPoint2 = array2[num];
						if (buildDrawPoint2 != null && buildDrawPoint2 != buildDrawPoint)
						{
							bool flag = num == 0 && !buildDrawShape.IsClosed;
							Colour colour;
							if (buildDrawPoint.IsValid)
							{
								colour = (flag ? EndLineColour : MainLineColour);
							}
							else
							{
								colour = (flag ? InvalidEndLineColour : InvalidLineColour);
							}
							Vector3 position = buildDrawPoint.Position;
							Vector3 position2 = buildDrawPoint2.Position;
							list.Add(new ShapeVertex
							{
								Position = new Vector4(position.X, position.Y, 0f, 1f),
								Normal = Vector3.UnitZ,
								Colour = colour
							});
							list.Add(new ShapeVertex
							{
								Position = new Vector4(position2.X, position2.Y, 0f, 1f),
								Normal = Vector3.UnitZ,
								Colour = colour
							});
						}
					}
				}
			}
		}
		if (list.Count == 0)
		{
			SetPiece(null);
			return;
		}
		if (Piece == null)
		{
			Piece piece = Shape.CreateLineListPiece(list.ToArray(), "BuildDrawing");
			SetPiece(piece);
		}
		else
		{
			Shape obj = Piece.GetFirstMesh() as Shape;
			obj.SetVertices(list.ToArray());
			obj.UpdateBounds();
			obj.UpdateType = MeshUpdateType.Full;
			obj.UpdateThisFrame = true;
		}
		UpdateBounds();
	}

	private static Piece CreateSquarePiece(float size, Colour c)
	{
		Vector2 vector = new Vector2(0f - size);
		Vector2 vector2 = new Vector2(size);
		return Shape.CreateLineListPiece(new ShapeVertex[8]
		{
			new ShapeVertex
			{
				Position = new Vector4(vector.X, vector.Y, 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			},
			new ShapeVertex
			{
				Position = new Vector4(vector2.X, vector.Y, 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			},
			new ShapeVertex
			{
				Position = new Vector4(vector.X, vector2.Y, 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			},
			new ShapeVertex
			{
				Position = new Vector4(vector2.X, vector2.Y, 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			},
			new ShapeVertex
			{
				Position = new Vector4(vector.X, vector.Y, 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			},
			new ShapeVertex
			{
				Position = new Vector4(vector.X, vector2.Y, 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			},
			new ShapeVertex
			{
				Position = new Vector4(vector2.X, vector.Y, 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			},
			new ShapeVertex
			{
				Position = new Vector4(vector2.X, vector2.Y, 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			}
		}, "BuildDrawingSquare");
	}
}
