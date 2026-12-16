using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Editor;

public class BuildDrawTool : BuildRayTool
{
	public enum DrawToolMode
	{
		PlacePaper,
		PlacePoint
	}

	private DrawToolMode Mode;

	private BuildPaperOverlay PaperOverlay = new BuildPaperOverlay();

	private float GridSnapDist = 0.01f;

	private float ShapeCloseDist = 0.01f;

	private float HoverPointDist = 0.01f;

	private float PaperStartSize = 0.3f;

	private Vector3 EyePos;

	private Vector3 TargetPos;

	private string TargetText;

	private BuildEntity TargetEntity;

	private BuildDrawNode DrawNode;

	private BuildDrawShape DrawShape;

	private BuildDrawPoint DrawPoint;

	private BuildDrawPoint HoverPoint;

	private Vector2 PaperStartMin;

	private Vector2 PaperStartMax;

	private BuildDrawPointType PointType;

	private int PointStep;

	private Entity CrossEntity = new Entity
	{
		Name = "DrawingPreviewPoint",
		Piece = CreateCrosshairPiece(0.01f, PreviewCrossColour)
	};

	private Entity LineEntity = new Entity
	{
		Name = "DrawingPreviewLine",
		Piece = CreateLinePiece(PreviewLineColour)
	};

	private Entity CurveEntity = new Entity
	{
		Name = "DrawingPreviewCurve",
		Piece = CreateCurvePiece(PreviewLineColour)
	};

	private Entity CircleEntity = new Entity
	{
		Name = "DrawingPreviewCircle",
		Piece = CreateCirclePiece(PreviewLineColour)
	};

	private static Colour PreviewLineColour = new Colour(0f, 0f, 0f, 0.05f);

	private static Colour PreviewCrossColour = new Colour(0f, 0f, 0f, 0.5f);

	public (string, string)[] PlacePaperHints = new (string, string)[2]
	{
		("Fire", "Start new drawing"),
		("ToolRotateLeft,ToolRotateRight", "Rotate")
	};

	public (string, string)[] PlacePaperExHints = new (string, string)[1] { ("Fire", "Edit existing drawing") };

	public (string, string)[] PlacePointHints = new (string, string)[5]
	{
		("ToolModeUp", "Previous point type"),
		("ToolModeDown", "Next point type"),
		("Fire", "Place point"),
		("Fire2", "Remove point"),
		("Reload2", "Finish drawing")
	};

	public (string, string)[] PlacePointExHints = new (string, string)[4]
	{
		("ToolModeUp", "Previous point type"),
		("ToolModeDown", "Next point type"),
		("Fire", "Place point"),
		("Fire2", "Cancel drawing")
	};

	public BuildDrawTool(BuildSystem bs)
		: base(bs, "BuildDraw", "Draw 2D", "WORK IN PROGRESS: \nDraw on a 2D plane")
	{
		IconTexture = Player.GetHotbarIcon("HotbarDraw");
		CanAim = false;
		EnableAxisAlign = true;
		ShowPreviewWhenNoHit = true;
		AutoEnableSnapping = true;
		SnapDistanceApparent = 0.1f;
		EnableRotating = true;
	}

	private void Clear()
	{
		Player?.UI?.HoverText?.UpdateHoverText(null);
		TargetEntity = null;
		DrawNode = null;
		DrawShape = null;
		DrawPoint = null;
		PointType = BuildDrawPointType.Line;
		PointStep = 0;
	}

	public override void Reset()
	{
		Mode = DrawToolMode.PlacePaper;
		Clear();
	}

	public override void Equip(Player player)
	{
		base.Equip(player);
	}

	public override void Unequip()
	{
		Player?.UI?.HoverText?.UpdateHoverText(null);
		base.Unequip();
	}

	public override void Use(int type)
	{
		if (Player == null)
		{
			return;
		}
		switch (type)
		{
		case 0:
			switch (Mode)
			{
			case DrawToolMode.PlacePaper:
				PerformPlacePaper();
				break;
			case DrawToolMode.PlacePoint:
				PerformPlacePoint();
				break;
			}
			break;
		case 1:
			switch (Mode)
			{
			case DrawToolMode.PlacePaper:
				CancelPlacePaper();
				break;
			case DrawToolMode.PlacePoint:
				CancelPlacePoint();
				break;
			}
			break;
		}
	}

	public override void Reload(int type)
	{
		if (Player != null && type == 1)
		{
			DrawToolMode mode = Mode;
			if (mode != DrawToolMode.PlacePaper && mode == DrawToolMode.PlacePoint)
			{
				FinishDrawing();
			}
		}
	}

	public override void Update(float elapsed)
	{
		base.Update(elapsed);
	}

	public override void EditorUpdate(float elapsed)
	{
		if (Player.Input != null)
		{
			NeedsReload = true;
			FollowMouseInMenu = Mode == DrawToolMode.PlacePoint;
			base.EditorUpdate(elapsed);
		}
	}

	protected override Quaternion GetRayHitOrientation(in Vector3 hitnorm, in Vector3 raydir, bool hit)
	{
		if (hit)
		{
			return base.GetRayHitOrientation(in hitnorm, in raydir, hit: true);
		}
		Vector3 z = (AxisAlign ? raydir.GetAxisVec() : raydir);
		if (Vector3.Dot(z, raydir) > 0f)
		{
			z = -z;
		}
		Vector3 vector = Vector3.Abs(z);
		Vector3 vector2 = (((vector.X >= vector.Y && vector.X >= vector.Z) || vector.Y >= vector.Z) ? new Vector3(0f, 0f, -1f) : new Vector3(0f, -1f, 0f));
		Vector3 x = Vector3.Normalize(Vector3.Cross(z, vector2));
		return QuaternionExt.CreateFromBasis(in x, Vector3.Normalize(Vector3.Cross(z, x)), in z);
	}

	protected override void UpdateRayTool()
	{
		if (Player.Input != null)
		{
			switch (Mode)
			{
			case DrawToolMode.PlacePaper:
				UpdatePlacePaper();
				break;
			case DrawToolMode.PlacePoint:
				UpdatePlacePoint();
				break;
			}
			Player?.UI?.HoverText?.UpdateHoverText(TargetText);
		}
	}

	private void UpdatePlacePaper()
	{
		BuildDrawNode hoveredDrawing = GetHoveredDrawing(in RayIntersection.Ray);
		if (hoveredDrawing != null)
		{
			BuildEntity buildEntity = hoveredDrawing.BuildEntity;
			Vector3 position = buildEntity.Position;
			Quaternion orientation = buildEntity.Orientation;
			Vector2 min = hoveredDrawing.BoundingBox.Minimum.XY();
			Vector2 max = hoveredDrawing.BoundingBox.Maximum.XY();
			Vector2 vector = (max - min) * 0.1f;
			min -= vector;
			max += vector;
			TargetEntity = buildEntity;
			PaperOverlay.SetPaperSize(in min, in max);
			PaperOverlay.SetTransform(in position, in orientation);
			BuildSystem.DrawOverlay(PaperOverlay);
			BuildSystem.DrawBuildOverlays(TargetEntity);
			TargetText = null;
			DrawNode = hoveredDrawing;
			UpdateInputHints(PlacePaperExHints);
		}
		else
		{
			TargetEntity = RayIntersection.CurrentHitEntity as BuildEntity;
			float num = HitDistance * PaperStartSize;
			PaperOverlay.SetPaperSize(new Vector2(0f - num), new Vector2(num));
			PaperOverlay.SetTransform(in HitPosition, in HitOrientation);
			BuildSystem.DrawOverlay(PaperOverlay);
			BuildSystem.DrawBuildOverlays(TargetEntity);
			TargetText = null;
			DrawNode = null;
			UpdateInputHints(PlacePaperHints);
		}
	}

	private void UpdatePlacePoint()
	{
		BuildDrawPointType pointType = PointType;
		InputManager input = Player.Input;
		if (input.IsOverrideButtonJustPressed("ToolModeUp"))
		{
			PointType = GetNextPointType(-1);
		}
		if (input.IsOverrideButtonJustPressed("ToolModeDown"))
		{
			PointType = GetNextPointType(1);
		}
		Ray ray = RayIntersection.Ray;
		ray.Position = PaperOverlay.WorldTransformInv.MultiplyW(in ray.Position);
		ray.Direction = PaperOverlay.WorldTransformInv.MultiplyRot(in ray.Direction);
		EyePos = ray.Position;
		Plane plane = new Plane(Vector3.UnitZ, 0f);
		bool flag = ray.Intersects(ref plane, out Vector3 point);
		float num = (point - EyePos).Length();
		if (EnableSnapping && GridSnapDist > 0f)
		{
			TrySnapToGrid(ref point, num);
			num = (point - EyePos).Length();
		}
		BuildSystem.DrawOverlay(PaperOverlay);
		BuildSystem.DrawBuildOverlays(TargetEntity);
		DrawNode?.DrawingOverlay.DrawPointEntities(BuildSystem, in EyePos);
		if (flag)
		{
			HoverPoint = DrawNode?.FindPoint(in point, num * HoverPointDist);
			if (HoverPoint != null)
			{
				point = HoverPoint.Position;
			}
			Vector3 position = PaperOverlay.Position;
			Quaternion orientation = PaperOverlay.Orientation;
			float value = (point - EyePos).Length();
			Vector3 position2 = position + orientation.Multiply(in point);
			CrossEntity.SetTransform(in position2, in orientation, new Vector3(value));
			BuildSystem.DrawOverlay(CrossEntity);
			BuildDrawShape buildDrawShape = DrawNode?.GetLastShape();
			BuildDrawPoint buildDrawPoint = buildDrawShape?.GetLastPoint();
			if (buildDrawPoint != null && !buildDrawShape.IsClosed)
			{
				Vector3 vector = point - buildDrawPoint.Position;
				float value2 = vector.Length();
				float angle = MathF.Atan2(vector.Y, vector.X);
				if (PointType == BuildDrawPointType.Line)
				{
					Quaternion orientation2 = orientation * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle);
					Vector3 position3 = position + orientation.Multiply(in buildDrawPoint.Position);
					LineEntity.SetTransform(in position3, in orientation2, new Vector3(value2));
					BuildSystem.DrawOverlay(LineEntity);
				}
				else if (PointType == BuildDrawPointType.Arc)
				{
					Vector3 position4 = position + orientation.Multiply(in point);
					CircleEntity.SetTransform(in position4, in orientation, new Vector3(value2));
					BuildSystem.DrawOverlay(CircleEntity);
				}
			}
			UpdateInputHints((buildDrawPoint != null) ? PlacePointHints : PlacePointExHints);
		}
		else
		{
			UpdateInputHints(null);
		}
		Vector3 vector2 = (flag ? point : Vector3.Zero);
		if (vector2 != TargetPos || pointType != PointType)
		{
			TargetPos = vector2;
			TargetText = (flag ? $"{PointType}\n{FloatUtil.GetVector2StringFormat(point.XY(), "G3")}" : null);
		}
	}

	private void PerformPlacePaper()
	{
		if (DrawNode != null)
		{
			DrawShape = DrawNode?.GetLastShape();
			DrawPoint = DrawShape?.GetLastPoint();
		}
		else
		{
			if (TargetEntity == null)
			{
				TargetEntity = BuildSystem.CreateBuildEntity(PaperOverlay.Position, PaperOverlay.Orientation);
			}
			DrawShape = null;
			DrawPoint = null;
		}
		PointStep = 0;
		PaperStartMin = PaperOverlay.Min;
		PaperStartMax = PaperOverlay.Max;
		Mode = DrawToolMode.PlacePoint;
	}

	private void CancelPlacePaper()
	{
		if (TargetEntity != null && TargetEntity.IsEmpty)
		{
			BuildSystem.DeleteBuildEntity(TargetEntity);
			TargetEntity = null;
		}
		DrawNode = null;
		DrawShape = null;
		DrawPoint = null;
		PointStep = 0;
	}

	private void PerformPlacePoint()
	{
		if (DrawNode == null)
		{
			DrawNode = TargetEntity?.CreateDrawNode();
		}
		if (DrawShape == null || DrawShape.IsClosed)
		{
			DrawShape = DrawNode?.CreateShape();
		}
		if (DrawShape != null)
		{
			BuildDrawPoint lastPoint = DrawShape.GetLastPoint();
			if (PointType == BuildDrawPointType.Arc && lastPoint != null && PointStep == 0)
			{
				lastPoint.ArcCenter = TargetPos;
				lastPoint.ArcRadius = (TargetPos - lastPoint.Position).Length();
				PointStep = 1;
			}
			float tolerance = (TargetPos - EyePos).Length() * ShapeCloseDist;
			if (!DrawShape.TryCloseShape(in TargetPos, tolerance))
			{
				DrawPoint = DrawShape.CreatePoint(in TargetPos);
			}
		}
		else
		{
			DrawPoint = null;
			PointStep = 0;
		}
		DrawNode?.UpdateGeometry();
		TryResizePaper();
	}

	private void CancelPlacePoint()
	{
		if (DrawPoint == null)
		{
			Mode = DrawToolMode.PlacePaper;
		}
		else
		{
			if (DrawShape == null || DrawShape.IsEmpty)
			{
				return;
			}
			if (DrawShape.IsClosed)
			{
				DrawShape.ReOpenShape();
			}
			else
			{
				DrawShape.DeletePoint(DrawPoint);
				DrawPoint = DrawShape.GetLastPoint();
				if (DrawShape.IsEmpty && DrawNode != null)
				{
					DrawNode.DeleteShape(DrawShape);
					DrawShape = null;
					if (!DrawNode.IsEmpty)
					{
						DrawShape = DrawNode.GetLastShape();
						DrawPoint = DrawShape?.GetLastPoint();
					}
					else if (TargetEntity != null)
					{
						TargetEntity.DeleteDrawNode(DrawNode);
						DrawNode = null;
					}
				}
			}
			DrawNode?.UpdateGeometry();
			TryResizePaper();
		}
	}

	private void FinishDrawing()
	{
		if (Mode == DrawToolMode.PlacePoint)
		{
			if (DrawShape != null && DrawShape.IsEmpty)
			{
				DrawNode?.DeleteShape(DrawShape);
			}
			if (DrawNode != null && DrawNode.IsEmpty)
			{
				TargetEntity?.DeleteDrawNode(DrawNode);
			}
			if (TargetEntity != null && TargetEntity.IsEmpty)
			{
				BuildSystem.DeleteBuildEntity(TargetEntity);
			}
			Clear();
			Mode = DrawToolMode.PlacePaper;
		}
	}

	private void TrySnapToGrid(ref Vector3 pos, float eyedist)
	{
		float num = GridSnapDist * eyedist;
		float gridResolution = PaperOverlay.GridResolution;
		Vector3 vector = (pos / gridResolution).Round() * gridResolution;
		Vector3 vector2 = (vector - pos).Abs();
		if (vector2.X < num)
		{
			pos.X = vector.X;
		}
		if (vector2.Y < num)
		{
			pos.Y = vector.Y;
		}
		if (vector2.Z < num)
		{
			pos.Z = vector.Z;
		}
		if (pos.X == -0f)
		{
			pos.X = 0f;
		}
		if (pos.Y == -0f)
		{
			pos.Y = 0f;
		}
		if (pos.Z == -0f)
		{
			pos.Z = 0f;
		}
	}

	private void TryResizePaper()
	{
		BuildDrawShape[] array = DrawNode?.Shapes;
		if (array == null)
		{
			return;
		}
		Vector2 min = PaperStartMin;
		Vector2 max = PaperStartMax;
		Vector2 vector = (max - min) * 0.1f;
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
					Vector2 vector2 = buildDrawPoint.Position.XY();
					min = Vector2.Min(min, vector2 - vector);
					max = Vector2.Max(max, vector2 + vector);
				}
			}
		}
		PaperOverlay.SetPaperSize(in min, in max);
	}

	private BuildDrawPointType GetNextPointType(int direction)
	{
		if (direction > 0)
		{
			switch (PointType)
			{
			case BuildDrawPointType.Line:
				return BuildDrawPointType.Arc;
			case BuildDrawPointType.Arc:
				return BuildDrawPointType.Line;
			}
		}
		else
		{
			switch (PointType)
			{
			case BuildDrawPointType.Line:
				return BuildDrawPointType.Arc;
			case BuildDrawPointType.Arc:
				return BuildDrawPointType.Line;
			}
		}
		return BuildDrawPointType.Line;
	}

	private BuildDrawNode GetHoveredDrawing(in Ray ray)
	{
		List<BuildEntity> list = BuildSystem?.Entities;
		if (list == null)
		{
			return null;
		}
		float num = float.MaxValue;
		BuildDrawNode result = null;
		foreach (BuildEntity item in list)
		{
			BuildDrawNode[] array = item?.DrawNodes;
			if (array == null)
			{
				continue;
			}
			BuildDrawNode[] array2 = array;
			foreach (BuildDrawNode buildDrawNode in array2)
			{
				BuildDrawingOverlay buildDrawingOverlay = buildDrawNode?.DrawingOverlay;
				if (buildDrawingOverlay == null)
				{
					continue;
				}
				Ray ray2 = new Ray
				{
					Position = buildDrawingOverlay.WorldTransformInv.MultiplyW(in ray.Position),
					Direction = buildDrawingOverlay.WorldTransformInv.MultiplyRot(in ray.Direction)
				};
				Plane plane = new Plane(Vector3.UnitZ, 0f);
				if (ray2.Intersects(ref plane, out float distance) && distance < num)
				{
					BoundingBox boundingBox = buildDrawNode.BoundingBox;
					Vector3 vector = ray2.Position + ray2.Direction * distance;
					if (!(vector.X < boundingBox.Minimum.X) && !(vector.X > boundingBox.Maximum.X) && !(vector.Y < boundingBox.Minimum.Y) && !(vector.Y > boundingBox.Maximum.Y))
					{
						num = distance;
						result = buildDrawNode;
					}
				}
			}
		}
		return result;
	}

	private static Piece CreateCrosshairPiece(float size, Colour c)
	{
		Vector2 vector = new Vector2(0f - size);
		Vector2 vector2 = new Vector2(size);
		return Shape.CreateLineListPiece(new ShapeVertex[4]
		{
			new ShapeVertex
			{
				Position = new Vector4(vector.X, 0f, 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			},
			new ShapeVertex
			{
				Position = new Vector4(vector2.X, 0f, 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			},
			new ShapeVertex
			{
				Position = new Vector4(0f, vector.Y, 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			},
			new ShapeVertex
			{
				Position = new Vector4(0f, vector2.Y, 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			}
		}, "BuildDrawCrosshair");
	}

	private static Piece CreateLinePiece(Colour c)
	{
		return Shape.CreateLineListPiece(new ShapeVertex[2]
		{
			new ShapeVertex
			{
				Position = new Vector4(0f, 0f, 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			},
			new ShapeVertex
			{
				Position = new Vector4(1f, 0f, 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			}
		}, "BuildDrawLine");
	}

	private static Piece CreateCurvePiece(Colour c)
	{
		ShapeVertex[] array = new ShapeVertex[50 * 2];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = new ShapeVertex
			{
				Position = new Vector4(0f, 0f, 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			};
		}
		return Shape.CreateLineListPiece(array, "BuildDrawCurve");
	}

	private static Piece CreateCirclePiece(Colour c)
	{
		int num = 50;
		float num2 = (float)Math.PI * 2f;
		ShapeVertex[] array = new ShapeVertex[num * 2];
		for (int i = 0; i < num; i++)
		{
			float x = num2 * (float)i / (float)num;
			float x2 = num2 * (float)(i + 1) / (float)num;
			int num3 = i * 2;
			int num4 = num3 + 1;
			array[num3] = new ShapeVertex
			{
				Position = new Vector4(MathF.Cos(x), MathF.Sin(x), 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			};
			array[num4] = new ShapeVertex
			{
				Position = new Vector4(MathF.Cos(x2), MathF.Sin(x2), 0f, 1f),
				Normal = Vector3.UnitZ,
				Colour = c
			};
		}
		return Shape.CreateLineListPiece(array, "BuildDrawCircle");
	}
}
