using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;

namespace Vanta.Core.Editor;

public abstract class BuildBrushTool : BuildRayTool
{
	public class BuildBrushPreview : Entity
	{
		public float Radius = 1f;

		public float Thickness = 0.1f;

		public int LineDetail = 100;

		public Colour LineColour = new Colour(1f, 1f, 1f, 1f);

		public BuildBrushPreview()
		{
			Name = "BuildBrushPreview";
			DisableMouseSelect = true;
			BuildPiece();
		}

		public virtual void SetRadius(float radius)
		{
			if (Radius != radius)
			{
				Radius = radius;
				SetScale(new Vector3(radius));
			}
		}

		protected virtual void BuildPiece()
		{
			Colour lineColour = LineColour;
			Colour lineColour2 = LineColour;
			lineColour2.A = 0;
			float z = 0.1f;
			ShapeVertex[] array = new ShapeVertex[LineDetail * 3];
			for (int i = 0; i < LineDetail; i++)
			{
				float x = (float)Math.PI * 2f * (float)i / (float)LineDetail;
				int num = i * 3;
				int num2 = num + 1;
				int num3 = num + 2;
				Vector2 vector = new Vector2(MathF.Cos(x), MathF.Sin(x));
				Vector2 vector2 = vector * (1f - Thickness);
				Vector2 vector3 = vector * (1f + Thickness);
				array[num] = new ShapeVertex
				{
					Position = new Vector4(vector3.X, vector3.Y, z, 1f),
					Colour = lineColour2,
					Normal = Vector3.UnitZ
				};
				array[num2] = new ShapeVertex
				{
					Position = new Vector4(vector.X, vector.Y, z, 1f),
					Colour = lineColour,
					Normal = Vector3.UnitZ
				};
				array[num3] = new ShapeVertex
				{
					Position = new Vector4(vector2.X, vector2.Y, z, 1f),
					Colour = lineColour2,
					Normal = Vector3.UnitZ
				};
			}
			ushort[] array2 = new ushort[LineDetail * 12];
			for (int j = 0; j < LineDetail; j++)
			{
				int num4 = j * 12;
				ushort num5 = (ushort)(j * 3);
				ushort num6 = (ushort)(num5 + 1);
				ushort num7 = (ushort)(num5 + 2);
				ushort num8 = (ushort)((j != LineDetail - 1) ? ((uint)(num5 + 3)) : 0u);
				ushort num9 = (ushort)(num8 + 1);
				ushort num10 = (ushort)(num8 + 2);
				array2[num4] = num5;
				array2[num4 + 1] = num8;
				array2[num4 + 2] = num6;
				array2[num4 + 3] = num6;
				array2[num4 + 4] = num8;
				array2[num4 + 5] = num9;
				array2[num4 + 6] = num6;
				array2[num4 + 7] = num9;
				array2[num4 + 8] = num7;
				array2[num4 + 9] = num7;
				array2[num4 + 10] = num9;
				array2[num4 + 11] = num10;
			}
			Shape shape = Shape.Create("BrushOutlineShape", array, array2);
			shape.SetCoreShader<CloudShader>(ShaderBucket.CloudAndFog2);
			Piece piece = new Piece(shape);
			piece.ImmediateLoad = true;
			SetPiece(piece);
		}
	}

	protected BuildBrushPreview BrushPreview = new BuildBrushPreview();

	protected float BrushRadius = 1f;

	protected float BrushMinRadius = 0.1f;

	protected float BrushMaxRadius = 10f;

	protected float BrushRadiusStep = 1.1f;

	protected float BrushRadiusMaxHitDistMult = 20f;

	public float[] BrushRadiusOptions = new float[11]
	{
		0.1f, 0.2f, 0.3f, 0.5f, 0.7f, 1f, 2f, 3f, 5f, 7f,
		10f
	};

	public BuildBrushTool(BuildSystem bs, string id, string name, string desc)
		: base(bs, id, name, desc)
	{
		CanAim = false;
		AutomaticUseTime = 0.01f;
		AutomaticUseMaxOncePerFrame = true;
		InputHints = new (string, string)[2]
		{
			("ToolModeUp", "Increase brush radius"),
			("ToolModeDown", "Decrease brush radius")
		};
	}

	public override void EditorUpdate(float elapsed)
	{
		InputManager input = Player.Input;
		if (input != null)
		{
			if (input.IsOverrideButtonJustPressed("ToolModeUp"))
			{
				ChangeBrushRadius(dirUp: true);
			}
			if (input.IsOverrideButtonJustPressed("ToolModeDown"))
			{
				ChangeBrushRadius(dirUp: false);
			}
			BrushPreview.SetRadius(BrushRadius);
			RayIntersectionDist = BrushRadius * BrushRadiusMaxHitDistMult;
			base.EditorUpdate(elapsed);
		}
	}

	protected void ChangeBrushRadius(bool dirUp)
	{
		if (BrushRadiusOptions != null)
		{
			int num = 0;
			for (int i = 0; i < BrushRadiusOptions.Length && !(BrushRadiusOptions[i] > BrushRadius); i++)
			{
				num = i;
			}
			int num2 = Math.Max(0, Math.Min(BrushRadiusOptions.Length - 1, num + (dirUp ? 1 : (-1))));
			BrushRadius = BrushRadiusOptions[num2];
		}
		else if (dirUp)
		{
			BrushRadius = MathF.Min(BrushRadius * BrushRadiusStep, BrushMaxRadius);
		}
		else
		{
			BrushRadius = MathF.Max(BrushRadius / BrushRadiusStep, BrushMinRadius);
		}
	}

	protected override void CreatePreview()
	{
		Preview = BrushPreview;
	}
}
