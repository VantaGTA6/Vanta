using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;

namespace Vanta.Core.Editor;

public class GizmoModels
{
	public float LineSize = 0.015f;

	public float LineSizeDefault = 0.01f;

	public uint ColourX = 4278190335u;

	public uint ColourY = 4278255360u;

	public uint ColourZ = 4294901760u;

	public uint ColourHovered = 4278255615u;

	public uint ColourHoveredT = 2147549183u;

	public uint ColourDimRed = 4278190284u;

	public uint ColourDimGrey = 4286545791u;

	public float DefaultSize = 0.6f;

	public float DefaultArrowHeadLength = 0.1f;

	public float DefaultArrowHeadRadius = 0.05f;

	public float MoveSize = 1f;

	public float MoveSizeHovered = 1.1f;

	public float MovePlaneBoxSize = 0.36f;

	public float MoveAxisLineOffset = 0.18f;

	public float MoveArrowHeadLength = 0.3f;

	public float MoveArrowHeadRadius = 0.055f;

	public float ScaleSize = 1f;

	public float ScaleSizeHovered = 1.1f;

	public float ScaleSizeOuter = 1.215f;

	public float ScaleSizeOuterHovered = 1.26f;

	public float ScaleSizeTriangle = 0.7f;

	public float ScaleAxisLineOffset = 0.18f;

	public float ScaleHandleSize = 0.05f;

	public float RotateSize = 0.9f;

	public float RotateSizeHovered = 1.05f;

	public float RotateSizeOuter = 1.35f;

	public float RotateSizeOuterHovered = 1.4f;

	public float RotateSizeMask = 0.95f;

	public float RotateSizePivot = 0.3f;

	public float RotateSizePivotHovered = 0.4f;

	public float TransformSize = 1f;

	public float TransformSizeMove = 1f;

	public float TransformSizeMoveHovered = 1.1f;

	public float TransformSizeScale = 0.75f;

	public float TransformSizeScaleHovered = 0.77f;

	public float TransformSizeRotate = 0.9f;

	public float TransformSizeRotateHovered = 1.05f;

	public float TransformSizeRotateMask = 0.95f;

	public float TransformSizeOuter = 1.215f;

	public float TransformSizeOuterHovered = 1.26f;

	public float TransformMoveAxisLineOffset = 1.4f;

	public float TransformMoveAxisLineLength = 0.1f;

	public float TransformMoveArrowHeadLength = 0.3f;

	public float TransformMoveArrowHeadRadius = 0.055f;

	public float TransformScaleAxisLineOffset = 0.18f;

	public float TransformScaleHandleSize = 0.05f;

	public Piece MainPiece;

	public Model DefaultModel;

	public Model MoveModel;

	public Mesh MoveX;

	public Mesh MoveY;

	public Mesh MoveZ;

	public Mesh MoveXh;

	public Mesh MoveYh;

	public Mesh MoveZh;

	public Mesh MoveXYh;

	public Mesh MoveXZh;

	public Mesh MoveYZh;

	public Model ScaleModel;

	public Mesh ScaX;

	public Mesh ScaY;

	public Mesh ScaZ;

	public Mesh ScaXh;

	public Mesh ScaYh;

	public Mesh ScaZh;

	public Mesh ScaXYh;

	public Mesh ScaXZh;

	public Mesh ScaYZh;

	public Mesh ScaXYZ;

	public Mesh ScaXYZh;

	public Model RotateModel;

	public Mesh RotX;

	public Mesh RotY;

	public Mesh RotZ;

	public Mesh RotXh;

	public Mesh RotYh;

	public Mesh RotZh;

	public Mesh RotM;

	public Mesh RotXp;

	public Mesh RotYp;

	public Mesh RotZp;

	public Mesh RotXph;

	public Mesh RotYph;

	public Mesh RotZph;

	public Mesh RotXYZ;

	public Mesh RotXYZh;

	public Model TransformModel;

	public Mesh TMoveX;

	public Mesh TMoveY;

	public Mesh TMoveZ;

	public Mesh TMoveXh;

	public Mesh TMoveYh;

	public Mesh TMoveZh;

	public Mesh TScaX;

	public Mesh TScaY;

	public Mesh TScaZ;

	public Mesh TScaXh;

	public Mesh TScaYh;

	public Mesh TScaZh;

	public Mesh TRotX;

	public Mesh TRotY;

	public Mesh TRotZ;

	public Mesh TRotXh;

	public Mesh TRotYh;

	public Mesh TRotZh;

	public Mesh TRotM;

	public Mesh TXYZ;

	public Mesh TXYZh;

	public Model CamFacingScaleModel;

	public Model CamFacingRotateModel;

	public Model CamFacingTransformModel;

	public Piece CamFacingPiece;

	public Entity CamFacingEntity;

	private readonly Matrix3x4 DX = new Matrix3x4(-Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX, Vector3.Zero);

	private readonly Matrix3x4 DY = new Matrix3x4(Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY, Vector3.Zero);

	private readonly Matrix3x4 DZ = new Matrix3x4(Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, Vector3.Zero);

	public GizmoModels(bool create = true)
	{
		if (create)
		{
			CreateDefaultModel();
			CreateMoveModel();
			CreateScaleModel();
			CreateRotateModel();
			CreateTransformModel();
			CreatePieces();
		}
	}

	public void CreateDefaultModel()
	{
		float lineSizeDefault = LineSizeDefault;
		float defaultSize = DefaultSize;
		float headlength = DefaultArrowHeadLength * defaultSize;
		float headradius = DefaultArrowHeadRadius * defaultSize;
		Shape shape = MakeOverlay(Shape.CreateArrow(6, 6, invert: false, defaultSize, lineSizeDefault, headlength, headradius, ColourDimRed, DX));
		Shape shape2 = MakeOverlay(Shape.CreateArrow(6, 6, invert: false, defaultSize, lineSizeDefault, headlength, headradius, ColourDimRed, DY));
		Shape shape3 = MakeOverlay(Shape.CreateArrow(6, 6, invert: false, defaultSize, lineSizeDefault, headlength, headradius, ColourDimGrey, DZ));
		DefaultModel = new Model(shape, shape2, shape3);
	}

	public void CreateMoveModel()
	{
		float moveSize = MoveSize;
		float num = moveSize * MoveSizeHovered;
		float num2 = moveSize * MovePlaneBoxSize;
		float num3 = 2f * LineSize;
		float num4 = num3 * -0.5f;
		float lineSize = LineSize;
		float moveAxisLineOffset = MoveAxisLineOffset;
		float headlength = moveSize * MoveArrowHeadLength;
		float headradius = moveSize * MoveArrowHeadRadius;
		float headlength2 = num * MoveArrowHeadLength;
		float headradius2 = num * MoveArrowHeadRadius;
		Matrix3x4 dX = DX;
		dX.Translation = new Vector3(moveAxisLineOffset, 0f, 0f);
		Matrix3x4 dY = DY;
		dY.Translation = new Vector3(0f, moveAxisLineOffset, 0f);
		Matrix3x4 dZ = DZ;
		dZ.Translation = new Vector3(0f, 0f, moveAxisLineOffset);
		MoveX = MakeOverlay(Shape.CreateArrow(6, 6, invert: false, moveSize, LineSize, headlength, headradius, ColourX, dX));
		MoveY = MakeOverlay(Shape.CreateArrow(6, 6, invert: false, moveSize, LineSize, headlength, headradius, ColourY, dY));
		MoveZ = MakeOverlay(Shape.CreateArrow(6, 6, invert: false, moveSize, LineSize, headlength, headradius, ColourZ, dZ));
		MoveXh = MakeOverlay(Shape.CreateArrow(6, 6, invert: false, num, LineSize, headlength2, headradius2, ColourHovered, dX), enabled: false);
		MoveYh = MakeOverlay(Shape.CreateArrow(6, 6, invert: false, num, LineSize, headlength2, headradius2, ColourHovered, dY), enabled: false);
		MoveZh = MakeOverlay(Shape.CreateArrow(6, 6, invert: false, num, LineSize, headlength2, headradius2, ColourHovered, dZ), enabled: false);
		MoveXYh = MakeOverlay(Shape.CreateCube(signed: false, invert: false, 1f, ColourHoveredT, Matrix3x4.CreateTransform(new Vector3(lineSize, lineSize, num4), new Vector3(num2, num2, num3))), enabled: false);
		MoveXZh = MakeOverlay(Shape.CreateCube(signed: false, invert: false, 1f, ColourHoveredT, Matrix3x4.CreateTransform(new Vector3(lineSize, num4, lineSize), new Vector3(num2, num3, num2))), enabled: false);
		MoveYZh = MakeOverlay(Shape.CreateCube(signed: false, invert: false, 1f, ColourHoveredT, Matrix3x4.CreateTransform(new Vector3(num4, lineSize, lineSize), new Vector3(num3, num2, num2))), enabled: false);
		MoveModel = new Model(MoveXYh, MoveXZh, MoveYZh, MoveX, MoveY, MoveZ, MoveXh, MoveYh, MoveZh);
	}

	public void CreateScaleModel()
	{
		float scaleSize = ScaleSize;
		float num = scaleSize * ScaleSizeHovered;
		float radius = scaleSize * ScaleSizeOuter;
		float radius2 = scaleSize * ScaleSizeOuterHovered;
		float num2 = scaleSize * ScaleSizeTriangle;
		float num3 = 2f * LineSize;
		float num4 = num3 * -0.5f;
		float lineSize = LineSize;
		float scaleAxisLineOffset = ScaleAxisLineOffset;
		float num5 = scaleSize - scaleAxisLineOffset;
		float num6 = num - scaleAxisLineOffset;
		float size = scaleSize * ScaleHandleSize;
		Matrix3x4 dX = DX;
		dX.Translation = new Vector3(scaleAxisLineOffset, 0f, 0f);
		Matrix3x4 dY = DY;
		dY.Translation = new Vector3(0f, scaleAxisLineOffset, 0f);
		Matrix3x4 dZ = DZ;
		dZ.Translation = new Vector3(0f, 0f, scaleAxisLineOffset);
		Matrix3x4 value = Matrix3x4.CreateTranslation(new Vector3(0f, 0f, num5));
		Matrix3x4 value2 = Matrix3x4.CreateTranslation(new Vector3(0f, 0f, num6));
		Shape shape = Shape.Combine(Shape.CreateCylinder2(6, invert: false, LineSize, num5, ColourX), Shape.CreateCube(signed: true, invert: false, size, ColourX, value));
		Shape shape2 = Shape.Combine(Shape.CreateCylinder2(6, invert: false, LineSize, num5, ColourY), Shape.CreateCube(signed: true, invert: false, size, ColourY, value));
		Shape shape3 = Shape.Combine(Shape.CreateCylinder2(6, invert: false, LineSize, num5, ColourZ), Shape.CreateCube(signed: true, invert: false, size, ColourZ, value));
		Shape shape4 = Shape.Combine(Shape.CreateCylinder2(6, invert: false, LineSize, num6, ColourHovered), Shape.CreateCube(signed: true, invert: false, size, ColourHovered, value2));
		ScaX = MakeOverlay(Shape.Transform(shape, dX));
		ScaY = MakeOverlay(Shape.Transform(shape2, dY));
		ScaZ = MakeOverlay(Shape.Transform(shape3, dZ));
		ScaXh = MakeOverlay(Shape.Transform(shape4, dX, copy: true), enabled: false);
		ScaYh = MakeOverlay(Shape.Transform(shape4, dY, copy: true), enabled: false);
		ScaZh = MakeOverlay(Shape.Transform(shape4, dZ, copy: true), enabled: false);
		ScaXYh = MakeOverlay(Shape.CreateTriPrism(new Vector3(num2, num2, num3), invert: false, ColourHoveredT, new Matrix3x4(Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, new Vector3(lineSize, lineSize, num4))), enabled: false);
		ScaXZh = MakeOverlay(Shape.CreateTriPrism(new Vector3(num2, num2, num3), invert: false, ColourHoveredT, new Matrix3x4(Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitY, new Vector3(lineSize, 0f - num4, lineSize))), enabled: false);
		ScaYZh = MakeOverlay(Shape.CreateTriPrism(new Vector3(num2, num2, num3), invert: false, ColourHoveredT, new Matrix3x4(Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX, new Vector3(num4, lineSize, lineSize))), enabled: false);
		ScaXYZ = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, radius, LineSize, ColourDimGrey, DZ));
		ScaXYZh = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, radius2, LineSize, ColourHovered, DZ), enabled: false);
		ScaleModel = new Model(ScaX, ScaY, ScaZ, ScaXh, ScaYh, ScaZh, ScaXYh, ScaXZh, ScaYZh);
		CamFacingScaleModel = new Model(ScaXYZ, ScaXYZh);
	}

	public void CreateRotateModel()
	{
		float rotateSize = RotateSize;
		float radius = rotateSize * RotateSizeHovered;
		float radius2 = rotateSize * RotateSizeOuter;
		float radius3 = rotateSize * RotateSizeOuterHovered;
		float radius4 = rotateSize * RotateSizeMask;
		float height = rotateSize * RotateSizePivot;
		float height2 = rotateSize * RotateSizePivotHovered;
		RotX = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, rotateSize, LineSize, ColourX, DX));
		RotY = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, rotateSize, LineSize, ColourY, DY));
		RotZ = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, rotateSize, LineSize, ColourZ, DZ));
		RotXh = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, radius, LineSize, ColourHovered, DX), enabled: false);
		RotYh = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, radius, LineSize, ColourHovered, DY), enabled: false);
		RotZh = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, radius, LineSize, ColourHovered, DZ), enabled: false);
		RotM = MakeOverlay(Shape.CreateSphere(4, invert: false, radius4, 0u));
		RotXp = MakeOverlay(Shape.CreateCylinder2(6, invert: false, LineSize, height, ColourDimGrey, DX));
		RotYp = MakeOverlay(Shape.CreateCylinder2(6, invert: false, LineSize, height, ColourDimGrey, DY));
		RotZp = MakeOverlay(Shape.CreateCylinder2(6, invert: false, LineSize, height, ColourDimGrey, DZ));
		RotXph = MakeOverlay(Shape.CreateCylinder2(6, invert: false, LineSize, height2, ColourX, DX), enabled: false);
		RotYph = MakeOverlay(Shape.CreateCylinder2(6, invert: false, LineSize, height2, ColourY, DY), enabled: false);
		RotZph = MakeOverlay(Shape.CreateCylinder2(6, invert: false, LineSize, height2, ColourZ, DZ), enabled: false);
		RotXYZ = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, radius2, LineSize, ColourDimGrey, DZ));
		RotXYZh = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, radius3, LineSize, ColourHovered, DZ), enabled: false);
		RotateModel = new Model(RotXp, RotYp, RotZp, RotXph, RotYph, RotZph, RotM, RotX, RotY, RotZ, RotXh, RotYh, RotZh);
		CamFacingRotateModel = new Model(RotXYZ, RotXYZh);
	}

	public void CreateTransformModel()
	{
		float transformSize = TransformSize;
		float num = transformSize * TransformSizeMove;
		float num2 = num * TransformSizeMoveHovered;
		float num3 = num * TransformMoveArrowHeadLength;
		float headradius = num * TransformMoveArrowHeadRadius;
		float num4 = num2 * TransformMoveArrowHeadLength;
		float headradius2 = num2 * TransformMoveArrowHeadRadius;
		float length = num3 + num * TransformMoveAxisLineLength;
		float length2 = num4 + num2 * TransformMoveAxisLineLength;
		float transformMoveAxisLineOffset = TransformMoveAxisLineOffset;
		float num5 = transformSize * TransformSizeScale;
		float num6 = transformSize * TransformSizeScaleHovered;
		float transformScaleAxisLineOffset = TransformScaleAxisLineOffset;
		float num7 = num5 - transformScaleAxisLineOffset;
		float num8 = num6 - transformScaleAxisLineOffset;
		float size = transformSize * TransformScaleHandleSize;
		float num9 = transformSize * TransformSizeRotate;
		float radius = num9 * TransformSizeRotateHovered;
		float radius2 = num9 * TransformSizeRotateMask;
		float radius3 = transformSize * TransformSizeOuter;
		float radius4 = transformSize * TransformSizeOuterHovered;
		Matrix3x4 dX = DX;
		dX.Translation = new Vector3(transformMoveAxisLineOffset, 0f, 0f);
		Matrix3x4 dY = DY;
		dY.Translation = new Vector3(0f, transformMoveAxisLineOffset, 0f);
		Matrix3x4 dZ = DZ;
		dZ.Translation = new Vector3(0f, 0f, transformMoveAxisLineOffset);
		TMoveX = MakeOverlay(Shape.CreateArrow(6, 6, invert: false, length, LineSize, num3, headradius, ColourX, dX));
		TMoveY = MakeOverlay(Shape.CreateArrow(6, 6, invert: false, length, LineSize, num3, headradius, ColourY, dY));
		TMoveZ = MakeOverlay(Shape.CreateArrow(6, 6, invert: false, length, LineSize, num3, headradius, ColourZ, dZ));
		TMoveXh = MakeOverlay(Shape.CreateArrow(6, 6, invert: false, length2, LineSize, num4, headradius2, ColourHovered, dX), enabled: false);
		TMoveYh = MakeOverlay(Shape.CreateArrow(6, 6, invert: false, length2, LineSize, num4, headradius2, ColourHovered, dY), enabled: false);
		TMoveZh = MakeOverlay(Shape.CreateArrow(6, 6, invert: false, length2, LineSize, num4, headradius2, ColourHovered, dZ), enabled: false);
		Matrix3x4 dX2 = DX;
		dX2.Translation = new Vector3(transformScaleAxisLineOffset, 0f, 0f);
		Matrix3x4 dY2 = DY;
		dY2.Translation = new Vector3(0f, transformScaleAxisLineOffset, 0f);
		Matrix3x4 dZ2 = DZ;
		dZ2.Translation = new Vector3(0f, 0f, transformScaleAxisLineOffset);
		Matrix3x4 value = Matrix3x4.CreateTranslation(new Vector3(0f, 0f, num7));
		Matrix3x4 value2 = Matrix3x4.CreateTranslation(new Vector3(0f, 0f, num8));
		Shape shape = Shape.Combine(Shape.CreateCylinder2(6, invert: false, LineSize, num7, ColourX), Shape.CreateCube(signed: true, invert: false, size, ColourX, value));
		Shape shape2 = Shape.Combine(Shape.CreateCylinder2(6, invert: false, LineSize, num7, ColourY), Shape.CreateCube(signed: true, invert: false, size, ColourY, value));
		Shape shape3 = Shape.Combine(Shape.CreateCylinder2(6, invert: false, LineSize, num7, ColourZ), Shape.CreateCube(signed: true, invert: false, size, ColourZ, value));
		Shape shape4 = Shape.Combine(Shape.CreateCylinder2(6, invert: false, LineSize, num8, ColourHovered), Shape.CreateCube(signed: true, invert: false, size, ColourHovered, value2));
		TScaX = MakeOverlay(Shape.Transform(shape, dX2));
		TScaY = MakeOverlay(Shape.Transform(shape2, dY2));
		TScaZ = MakeOverlay(Shape.Transform(shape3, dZ2));
		TScaXh = MakeOverlay(Shape.Transform(shape4, dX2, copy: true), enabled: false);
		TScaYh = MakeOverlay(Shape.Transform(shape4, dY2, copy: true), enabled: false);
		TScaZh = MakeOverlay(Shape.Transform(shape4, dZ2, copy: true), enabled: false);
		TRotX = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, num9, LineSize, ColourX, DX));
		TRotY = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, num9, LineSize, ColourY, DY));
		TRotZ = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, num9, LineSize, ColourZ, DZ));
		TRotXh = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, radius, LineSize, ColourHovered, DX), enabled: false);
		TRotYh = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, radius, LineSize, ColourHovered, DY), enabled: false);
		TRotZh = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, radius, LineSize, ColourHovered, DZ), enabled: false);
		TRotM = MakeOverlay(Shape.CreateSphere(4, invert: false, radius2, 0u));
		TXYZ = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, radius3, LineSize, ColourDimGrey, DZ));
		TXYZh = MakeOverlay(Shape.CreateTorus(50, 8, invert: false, radius4, LineSize, ColourHovered, DZ), enabled: false);
		TransformModel = new Model(TMoveX, TMoveY, TMoveZ, TMoveXh, TMoveYh, TMoveZh, TScaX, TScaY, TScaZ, TScaXh, TScaYh, TScaZh, TRotM, TRotX, TRotY, TRotZ, TRotXh, TRotYh, TRotZh);
		CamFacingTransformModel = new Model(TXYZ, TXYZh);
	}

	public void CreatePieces()
	{
		MainPiece = new Piece("Gizmo", DefaultModel, MoveModel, ScaleModel, RotateModel, TransformModel);
		CamFacingPiece = new Piece("GizmoCamFacing", CamFacingScaleModel, CamFacingRotateModel, CamFacingTransformModel);
		CamFacingEntity = new Entity(CamFacingPiece);
		CamFacingEntity.UpdateBounds();
	}

	public void RenderThreadSync(GizmoMode mode, GizmoAxis hoveredAxis, GizmoAxis draggedAxis, GizmoMode hoveredMode, GizmoMode draggedMode)
	{
		DefaultModel.Enabled = mode == GizmoMode.None;
		MoveModel.Enabled = mode == GizmoMode.Move;
		ScaleModel.Enabled = mode == GizmoMode.Scale;
		RotateModel.Enabled = mode == GizmoMode.Rotate;
		TransformModel.Enabled = mode == GizmoMode.Transform;
		CamFacingScaleModel.Enabled = ScaleModel.Enabled;
		CamFacingRotateModel.Enabled = RotateModel.Enabled;
		CamFacingTransformModel.Enabled = TransformModel.Enabled;
		GizmoAxis gizmoAxis = ((draggedAxis != GizmoAxis.None) ? draggedAxis : hoveredAxis);
		switch (mode)
		{
		case GizmoMode.Move:
			MoveXYh.Enabled = (gizmoAxis & GizmoAxis.XY) == GizmoAxis.XY;
			MoveXZh.Enabled = (gizmoAxis & GizmoAxis.XZ) == GizmoAxis.XZ;
			MoveYZh.Enabled = (gizmoAxis & GizmoAxis.YZ) == GizmoAxis.YZ;
			MoveXh.Enabled = (gizmoAxis & GizmoAxis.X) != 0;
			MoveYh.Enabled = (gizmoAxis & GizmoAxis.Y) != 0;
			MoveZh.Enabled = (gizmoAxis & GizmoAxis.Z) != 0;
			MoveX.Enabled = !MoveXh.Enabled;
			MoveY.Enabled = !MoveYh.Enabled;
			MoveZ.Enabled = !MoveZh.Enabled;
			break;
		case GizmoMode.Scale:
			ScaXYh.Enabled = gizmoAxis == GizmoAxis.XY;
			ScaXZh.Enabled = gizmoAxis == GizmoAxis.XZ;
			ScaYZh.Enabled = gizmoAxis == GizmoAxis.YZ;
			ScaXh.Enabled = (gizmoAxis & GizmoAxis.X) != 0;
			ScaYh.Enabled = (gizmoAxis & GizmoAxis.Y) != 0;
			ScaZh.Enabled = (gizmoAxis & GizmoAxis.Z) != 0;
			ScaXYZh.Enabled = gizmoAxis == GizmoAxis.XYZ;
			ScaX.Enabled = !ScaXh.Enabled;
			ScaY.Enabled = !ScaYh.Enabled;
			ScaZ.Enabled = !ScaZh.Enabled;
			ScaXYZ.Enabled = !ScaXYZh.Enabled;
			break;
		case GizmoMode.Rotate:
			RotXh.Enabled = gizmoAxis == GizmoAxis.X;
			RotYh.Enabled = gizmoAxis == GizmoAxis.Y;
			RotZh.Enabled = gizmoAxis == GizmoAxis.Z;
			RotXYZh.Enabled = gizmoAxis == GizmoAxis.XYZ;
			RotXph.Enabled = RotXh.Enabled || RotXYZh.Enabled;
			RotYph.Enabled = RotYh.Enabled || RotXYZh.Enabled;
			RotZph.Enabled = RotZh.Enabled || RotXYZh.Enabled;
			RotX.Enabled = !RotXh.Enabled;
			RotY.Enabled = !RotYh.Enabled;
			RotZ.Enabled = !RotZh.Enabled;
			RotXYZ.Enabled = !RotXYZh.Enabled;
			RotXp.Enabled = !RotXph.Enabled;
			RotYp.Enabled = !RotYph.Enabled;
			RotZp.Enabled = !RotZph.Enabled;
			break;
		case GizmoMode.Transform:
		{
			GizmoMode gizmoMode = ((draggedMode != GizmoMode.None) ? draggedMode : hoveredMode);
			bool flag = gizmoMode == GizmoMode.Move;
			bool flag2 = gizmoMode == GizmoMode.Scale;
			bool flag3 = gizmoMode == GizmoMode.Rotate;
			TMoveXh.Enabled = flag && (gizmoAxis & GizmoAxis.X) != 0;
			TMoveYh.Enabled = flag && (gizmoAxis & GizmoAxis.Y) != 0;
			TMoveZh.Enabled = flag && (gizmoAxis & GizmoAxis.Z) != 0;
			TMoveX.Enabled = !TMoveXh.Enabled;
			TMoveY.Enabled = !TMoveYh.Enabled;
			TMoveZ.Enabled = !TMoveZh.Enabled;
			TScaXh.Enabled = flag2 && (gizmoAxis & GizmoAxis.X) != 0;
			TScaYh.Enabled = flag2 && (gizmoAxis & GizmoAxis.Y) != 0;
			TScaZh.Enabled = flag2 && (gizmoAxis & GizmoAxis.Z) != 0;
			TScaX.Enabled = !TScaXh.Enabled;
			TScaY.Enabled = !TScaYh.Enabled;
			TScaZ.Enabled = !TScaZh.Enabled;
			TRotXh.Enabled = flag3 && gizmoAxis == GizmoAxis.X;
			TRotYh.Enabled = flag3 && gizmoAxis == GizmoAxis.Y;
			TRotZh.Enabled = flag3 && gizmoAxis == GizmoAxis.Z;
			TRotX.Enabled = !TRotXh.Enabled;
			TRotY.Enabled = !TRotYh.Enabled;
			TRotZ.Enabled = !TRotZh.Enabled;
			TXYZh.Enabled = (flag3 | flag2) && gizmoAxis == GizmoAxis.XYZ;
			TXYZ.Enabled = !TXYZh.Enabled;
			break;
		}
		case (GizmoMode)3:
		case (GizmoMode)5:
		case (GizmoMode)6:
			break;
		}
	}

	public Shape MakeOverlay(Shape s, bool enabled = true)
	{
		s.SetOverlayShader<OverlayShader>(ShaderBucket.Overlay3);
		s.ShaderInputs = s.Shader.CreateShaderInputs();
		s.ShaderInputs.SetUInt32(1061757832u, 2u);
		s.ShaderInputs.SetFloat(402313102u, 2f);
		s.ShaderInputs.SetFloat(2302701152u, 8f);
		s.ShaderInputs.SetFloat(691835170u, 1f);
		s.ShaderInputs.SetFloat3(1506905892u, new Vector3(0.5f, 0f, 0f));
		s.Enabled = enabled;
		return s;
	}
}
