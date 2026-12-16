using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;

namespace Vanta.Core.Editor;

public class BuildPaperOverlay : Entity
{
	public Vector2 Min;

	public Vector2 Max;

	public float GridMaxCellsTarget = 80f;

	public float GridResolution;

	public int GridMinX;

	public int GridMinY;

	public int GridMaxX;

	public int GridMaxY;

	public int GridMajorIncrement = 5;

	public Colour GridMajorColour = new Colour(0f, 0.5f, 0.75f, 0.05f);

	public Colour GridMinorColour = new Colour(0f, 0.5f, 0.75f, 0.02f);

	public Colour GridXAxisColour = new Colour(0.75f, 0f, 0f, 0.1f);

	public Colour GridYAxisColour = new Colour(0f, 0.75f, 0f, 0.1f);

	public Colour PaperColour = new Colour(1f, 1f, 1f, 0.25f);

	public BuildPaperOverlay()
	{
		Name = "BuildPaperOverlay";
	}

	public void SetPaperSize(in Vector2 min, in Vector2 max)
	{
		Vector2 vector = (max - min) / GridMaxCellsTarget;
		vector.X = GetGridRes(vector.X);
		vector.Y = GetGridRes(vector.Y);
		float num = Math.Min(vector.X, vector.Y);
		int num2 = (int)Math.Floor(min.X / num);
		int num3 = (int)Math.Floor(min.Y / num);
		int num4 = (int)Math.Ceiling(max.X / num);
		int num5 = (int)Math.Ceiling(max.Y / num);
		if (GridResolution != num || GridMinX != num2 || GridMinY != num3 || GridMaxX != num4 || GridMaxY != num5)
		{
			GridResolution = num;
			GridMinX = num2;
			GridMinY = num3;
			GridMaxX = num4;
			GridMaxY = num5;
			Min = min;
			Max = max;
			BuildPiece();
		}
	}

	private void BuildPiece()
	{
		float x = ((float)GridMinX - 0.5f) * GridResolution;
		float x2 = ((float)GridMaxX + 0.5f) * GridResolution;
		float y = ((float)GridMinY - 0.5f) * GridResolution;
		float y2 = ((float)GridMaxY + 0.5f) * GridResolution;
		Colour paperColour = PaperColour;
		Colour paperColour2 = PaperColour;
		paperColour2.A = 0;
		float x3 = (float)GridMinX * GridResolution;
		float x4 = (float)GridMaxX * GridResolution;
		float y3 = (float)GridMinY * GridResolution;
		float y4 = (float)GridMaxY * GridResolution;
		ShapeVertex[] verts = new ShapeVertex[16]
		{
			new ShapeVertex
			{
				Position = new Vector4(x, y, 0f, 1f),
				Colour = paperColour2,
				Normal = Vector3.UnitZ
			},
			new ShapeVertex
			{
				Position = new Vector4(x3, y, 0f, 1f),
				Colour = paperColour2,
				Normal = Vector3.UnitZ
			},
			new ShapeVertex
			{
				Position = new Vector4(x4, y, 0f, 1f),
				Colour = paperColour2,
				Normal = Vector3.UnitZ
			},
			new ShapeVertex
			{
				Position = new Vector4(x2, y, 0f, 1f),
				Colour = paperColour2,
				Normal = Vector3.UnitZ
			},
			new ShapeVertex
			{
				Position = new Vector4(x, y3, 0f, 1f),
				Colour = paperColour2,
				Normal = Vector3.UnitZ
			},
			new ShapeVertex
			{
				Position = new Vector4(x3, y3, 0f, 1f),
				Colour = paperColour,
				Normal = Vector3.UnitZ
			},
			new ShapeVertex
			{
				Position = new Vector4(x4, y3, 0f, 1f),
				Colour = paperColour,
				Normal = Vector3.UnitZ
			},
			new ShapeVertex
			{
				Position = new Vector4(x2, y3, 0f, 1f),
				Colour = paperColour2,
				Normal = Vector3.UnitZ
			},
			new ShapeVertex
			{
				Position = new Vector4(x, y4, 0f, 1f),
				Colour = paperColour2,
				Normal = Vector3.UnitZ
			},
			new ShapeVertex
			{
				Position = new Vector4(x3, y4, 0f, 1f),
				Colour = paperColour,
				Normal = Vector3.UnitZ
			},
			new ShapeVertex
			{
				Position = new Vector4(x4, y4, 0f, 1f),
				Colour = paperColour,
				Normal = Vector3.UnitZ
			},
			new ShapeVertex
			{
				Position = new Vector4(x2, y4, 0f, 1f),
				Colour = paperColour2,
				Normal = Vector3.UnitZ
			},
			new ShapeVertex
			{
				Position = new Vector4(x, y2, 0f, 1f),
				Colour = paperColour2,
				Normal = Vector3.UnitZ
			},
			new ShapeVertex
			{
				Position = new Vector4(x3, y2, 0f, 1f),
				Colour = paperColour2,
				Normal = Vector3.UnitZ
			},
			new ShapeVertex
			{
				Position = new Vector4(x4, y2, 0f, 1f),
				Colour = paperColour2,
				Normal = Vector3.UnitZ
			},
			new ShapeVertex
			{
				Position = new Vector4(x2, y2, 0f, 1f),
				Colour = paperColour2,
				Normal = Vector3.UnitZ
			}
		};
		ushort[] inds = new ushort[54]
		{
			0, 1, 5, 5, 4, 0, 1, 2, 5, 5,
			2, 6, 2, 3, 6, 6, 3, 7, 4, 5,
			8, 8, 5, 9, 5, 6, 9, 9, 6, 10,
			6, 7, 10, 10, 7, 11, 8, 9, 12, 12,
			9, 13, 9, 10, 13, 13, 10, 14, 10, 11,
			15, 15, 14, 10
		};
		Shape shape = Shape.Create("Paper", verts, inds);
		shape.ShaderState = ShaderState.SolidNoDepth;
		int num = GridMaxX - GridMinX + 1;
		int num2 = GridMaxY - GridMinY + 1;
		ShapeVertex[] array = new ShapeVertex[(num + num2) * 2];
		int num3 = 0;
		for (int i = GridMinX; i <= GridMaxX; i++)
		{
			float x5 = (float)i * GridResolution;
			Colour colour;
			if (i != 0)
			{
				colour = ((i % GridMajorIncrement == 0) ? GridMajorColour : GridMinorColour);
			}
			else
			{
				colour = GridYAxisColour;
			}
			array[num3] = new ShapeVertex
			{
				Position = new Vector4(x5, y, 0f, 1f),
				Colour = colour,
				Normal = Vector3.UnitZ
			};
			array[num3 + 1] = new ShapeVertex
			{
				Position = new Vector4(x5, y2, 0f, 1f),
				Colour = colour,
				Normal = Vector3.UnitZ
			};
			num3 += 2;
		}
		for (int j = GridMinY; j <= GridMaxY; j++)
		{
			float y5 = (float)j * GridResolution;
			Colour colour2;
			if (j != 0)
			{
				colour2 = ((j % GridMajorIncrement == 0) ? GridMajorColour : GridMinorColour);
			}
			else
			{
				colour2 = GridXAxisColour;
			}
			array[num3] = new ShapeVertex
			{
				Position = new Vector4(x, y5, 0f, 1f),
				Colour = colour2,
				Normal = Vector3.UnitZ
			};
			array[num3 + 1] = new ShapeVertex
			{
				Position = new Vector4(x2, y5, 0f, 1f),
				Colour = colour2,
				Normal = Vector3.UnitZ
			};
			num3 += 2;
		}
		Shape shape2 = Shape.Create("PaperGrid", array, null, MeshTopology.LineList);
		shape2.ShaderState = ShaderState.SolidNoDepth;
		Piece piece = new Piece("PaperOverlay", 10000f, shape, shape2);
		piece.ImmediateLoad = true;
		SetPiece(piece);
	}

	private float GetGridRes(float r)
	{
		if (r <= 0.01f)
		{
			return 0.01f;
		}
		if (r <= 0.1f)
		{
			return 0.1f;
		}
		if (r <= 1f)
		{
			return 1f;
		}
		return 10f;
	}
}
