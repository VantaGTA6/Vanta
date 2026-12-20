using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Editor;

public class Gizmo : Entity
{
	public delegate void OperationVector3Handler(Vector3 oldValue, Vector3 newValue);

	public delegate void OperationQuaternionHandler(Quaternion oldValue, Quaternion newValue);

	public EditorScene Editor;

	public GizmoModels Models;

	public Camera Camera;

	public SceneViewProjection Projection;

	public Vector3 SelectionScale;

	public Vector3 SelectionPosition;

	public Quaternion SelectionOrientation;

	public EditorTransformSpace TransformSpace;

	public float PixelSize = 100f;

	public GizmoMode Mode;

	public GizmoAxis EnableAxes = GizmoAxis.XYZ;

	public GizmoAxis HoveredAxis;

	public GizmoMode HoveredMode;

	public GizmoAxis DraggedAxis;

	public GizmoMode DraggedMode;

	public Vector3 DraggedAxisDir;

	public Vector3 DraggedAxisSideDir;

	public Vector3 DraggedAxisSideDir1;

	public Vector3 DraggedAxisSideDir2;

	public Vector3 DragStartPosition;

	public Vector3 DragStartScale;

	public Quaternion DragStartOrientation;

	public Quaternion DragStartOrientationInv;

	public Quaternion DragStartSelOrientation;

	public Vector3 DragStartVec;

	public Vector3 DragScale;

	public bool IsDragging;

	public bool WasDragging;

	public float SnapAngleDegrees;

	/// <summary>Grid step in metres for move drags; 0 disables grid snapping.</summary>
	public float SnapMoveStep;

	public bool ScaleLockXY;

	public GizmoMode TransformOuterRingMode = GizmoMode.Scale;

	private readonly Vector3[] Axes = new Vector3[3]
	{
		Vector3.UnitX,
		Vector3.UnitY,
		Vector3.UnitZ
	};

	private readonly Vector3[] Sides1 = new Vector3[3]
	{
		Vector3.UnitY,
		Vector3.UnitZ,
		Vector3.UnitX
	};

	private readonly Vector3[] Sides2 = new Vector3[3]
	{
		Vector3.UnitZ,
		Vector3.UnitX,
		Vector3.UnitY
	};

	public event EventHandler OnOperationBegin;

	public event EventHandler OnOperationEnd;

	public event OperationVector3Handler OnMoveOperation;

	public event OperationVector3Handler OnScaleOperation;

	public event OperationQuaternionHandler OnRotateOperation;

	public Gizmo(EditorScene editor)
	{
		Editor = editor;
		Models = new GizmoModels();
		SetPiece(Models.MainPiece);
		UpdateBounds();
	}

	public void SetSelectionTransform(Level level, in Vector3 pos, in Quaternion ori, in Vector3 sca)
	{
		Level = level;
		SelectionScale = sca;
		SelectionPosition = pos;
		SelectionOrientation = ori;
	}

	public void SetSelectionTransform(EditorSelection selection)
	{
		Level = selection.Level;
		selection.GetTransform(out SelectionPosition, out SelectionOrientation, out SelectionScale);
	}

	public void Update(InputManager input, float elapsed)
	{
		RequireRenderThreadSync = true;
		SceneView overlayView = Editor.OverlayView;
		Camera = overlayView.Camera;
		Projection = overlayView.FindProjection(Level);
		if (Projection == null)
		{
			return;
		}
		Vector3 pos = SelectionPosition;
		SetTransform(in pos, (TransformSpace == EditorTransformSpace.ObjectSpace) ? SelectionOrientation : Quaternion.Identity, GetScaleForPosition(in pos));
		Ray mouseRay = Projection.GetMouseRay(input);
		Vector3 vector = (IsDragging ? DragStartPosition : Position);
		Quaternion a = (IsDragging ? DragStartOrientationInv : OrientationInv);
		mouseRay.Position = a.Multiply(mouseRay.Position - vector);
		mouseRay.Direction = a.Multiply(in mouseRay.Direction);
		switch (Mode)
		{
		case GizmoMode.Move:
			MoveUpdate(mouseRay, input, elapsed);
			break;
		case GizmoMode.Scale:
			ScaleUpdate(mouseRay, input);
			break;
		case GizmoMode.Rotate:
			RotateUpdate(mouseRay, input);
			break;
		case GizmoMode.Transform:
			TransformUpdate(mouseRay, input);
			break;
		}
		UpdateCamFacingTransform();
		Projection.Entities.Add(this);
		Projection.Entities.Add(Models.CamFacingEntity);
		if (IsDragging)
		{
			if (!input.MouseLButtonDown)
			{
				IsDragging = false;
				OnOperationEnd?.Invoke(this, EventArgs.Empty);
			}
			else
			{
				input.MouseControlDisableThisFrame = true;
			}
		}
		WasDragging = IsDragging;
	}

	private void MoveUpdate(Ray ray, InputManager input, float elapsed)
	{
		float num = Scale.X * Models.MoveSize;
		float axrad = 0.063f * num;
		float num2 = Models.MoveAxisLineOffset * num;
		float axend = 1.2f * num;
		float num3 = 0.4f * num;
		float num4 = 0.063f * num;
		float rad = num2;
		float hitd = float.MaxValue;
		GizmoAxis hitax = GizmoAxis.None;
		GetCenterRayHit(rad, in ray, ref hitd, ref hitax);
		for (int i = 0; i < 3; i++)
		{
			GetAxisRayHit(i, axrad, num2, axend, in ray, ref hitd, ref hitax);
			for (int j = i + 1; j < 3; j++)
			{
				BoundingBox box = new BoundingBox(Vector3.Zero, Axes[i] * num3 + Axes[j] * num3);
				BoundingBox box2 = new BoundingBox(Vector3.Zero, Axes[i] * num4 + Axes[j] * num4);
				if (ray.Intersects(ref box, out float distance) && !ray.Intersects(ref box2, out float _) && distance < hitd)
				{
					hitd = distance;
					hitax = (GizmoAxis)((1 << i) | (1 << j));
				}
			}
		}
		if (input.MouseControlDisabled)
		{
			hitax = GizmoAxis.None;
		}
		HoveredAxis = hitax;
		if (HoveredAxis != GizmoAxis.None && input.MouseControlLBJustPressed)
		{
			IsDragging = true;
			OnOperationBegin?.Invoke(this, EventArgs.Empty);
		}
		if (IsDragging && !WasDragging)
		{
			MoveDragStart(in ray);
		}
		else if (IsDragging)
		{
			MoveDragContinue(in ray);
		}
		else
		{
			DraggedAxis = GizmoAxis.None;
		}
	}

	private void ScaleUpdate(Ray ray, InputManager input)
	{
		float num = Scale.X * Models.ScaleSize;
		float axrad = 0.063f * num;
		float axstart = Models.ScaleAxisLineOffset * num;
		float axend = 1.2f * num;
		float num2 = 0.8f * num;
		float scaleSizeOuter = Models.ScaleSizeOuter;
		float num3 = 0.1f * num;
		float num4 = scaleSizeOuter * num;
		float irad = num4 - num3;
		float orad = num4 + num3;
		Vector3 camrel = GetCamRelPosition();
		float hitd = float.MaxValue;
		GizmoAxis hitax = GizmoAxis.None;
		Vector3 axx;
		for (int i = 0; i < 3; i++)
		{
			GetAxisRayHit(i, axrad, axstart, axend, in ray, ref hitd, ref hitax);
			if (!GetPlaneRayHit(in Axes[i], in Sides1[i], in ray, out var pos))
			{
				continue;
			}
			axx = Orientation.Multiply(in pos) + camrel;
			float num5 = axx.Length();
			if (num5 > hitd)
			{
				continue;
			}
			Vector3 vector = pos;
			float num6 = Vector3.Dot(vector, Axes[i]);
			float num7 = Vector3.Dot(vector, Sides1[i]);
			if (num6 > 0f && num7 > 0f && num6 < num2 && num7 < num2 && num6 + num7 < num2)
			{
				GizmoAxis gizmoAxis = GizmoAxis.None;
				switch (i)
				{
				case 0:
					gizmoAxis = GizmoAxis.Y;
					break;
				case 1:
					gizmoAxis = GizmoAxis.Z;
					break;
				case 2:
					gizmoAxis = GizmoAxis.X;
					break;
				}
				hitd = num5;
				hitax = (GizmoAxis)((1 << i) | (int)gizmoAxis);
			}
		}
		if (hitax == GizmoAxis.None && EnableAxes == GizmoAxis.XYZ && GetCamFacingRingRayHit(irad, orad, in camrel, in ray, out axx, out var _, out var _))
		{
			hitax = GizmoAxis.XYZ;
		}
		if (ScaleLockXY)
		{
			hitax = LockScaleXYAxes(hitax);
		}
		if (input.MouseControlDisabled)
		{
			hitax = GizmoAxis.None;
		}
		HoveredAxis = hitax;
		if (HoveredAxis != GizmoAxis.None && input.MouseControlLBJustPressed)
		{
			IsDragging = true;
			OnOperationBegin?.Invoke(this, EventArgs.Empty);
		}
		if (IsDragging && !WasDragging)
		{
			ScaleDragStart(in ray);
		}
		else if (IsDragging)
		{
			ScaleDragContinue(in ray);
		}
		else
		{
			DraggedAxis = GizmoAxis.None;
		}
	}

	private void RotateUpdate(Ray ray, InputManager input)
	{
		float x = Scale.X;
		float rotateSize = Models.RotateSize;
		float num = rotateSize * Models.RotateSizeOuter;
		float num2 = 0.15f * x;
		float num3 = 0.1f * x;
		float num4 = num * x;
		float num5 = rotateSize * x;
		float irad = num5 - num2 * 0.75f;
		float orad = num5 + num2;
		float irad2 = num4 - num3;
		float orad2 = num4 + num3;
		Vector3 camrel = GetCamRelPosition();
		float camdist = camrel.Length();
		float hitd = float.MaxValue;
		GizmoAxis hitax = GizmoAxis.None;
		Vector3 hitx = Vector3.UnitX;
		Vector3 hity = Vector3.UnitY;
		Vector3 hitz = Vector3.UnitZ;
		for (int i = 0; i < 3; i++)
		{
			GetAxisRingRayHit(i, x, irad, orad, camdist, in ray, ref hitd, ref hitax, ref hitx, ref hity, ref hitz);
		}
		if (hitax == GizmoAxis.None && EnableAxes == GizmoAxis.XYZ && GetCamFacingRingRayHit(irad2, orad2, in camrel, in ray, out var axx, out var axy, out var axz))
		{
			hitax = GizmoAxis.XYZ;
			hitx = axx;
			hity = axy;
			hitz = axz;
		}
		if (input.MouseControlDisabled)
		{
			hitax = GizmoAxis.None;
		}
		HoveredAxis = hitax;
		if (HoveredAxis != GizmoAxis.None && input.MouseControlLBJustPressed)
		{
			IsDragging = true;
			OnOperationBegin?.Invoke(this, EventArgs.Empty);
		}
		if (IsDragging && !WasDragging)
		{
			RotateDragStart(in ray, in hitx, in hity, in hitz);
		}
		else if (IsDragging)
		{
			RotateDragContinue(in ray);
		}
		else
		{
			DraggedAxis = GizmoAxis.None;
		}
	}

	private void TransformUpdate(Ray ray, InputManager input)
	{
		float num = Scale.X * Models.TransformSize;
		_ = Models.TransformSizeMove;
		_ = Models.TransformSizeScale;
		float num2 = num * Models.TransformSizeRotate;
		float axrad = 0.063f * num;
		float num3 = Models.TransformScaleAxisLineOffset * num;
		float axend = Models.TransformSizeScale * 1.2f * num;
		float num4 = (Models.TransformMoveAxisLineOffset - 0.1f) * num;
		float axend2 = num4 + (Models.TransformMoveArrowHeadLength + Models.TransformMoveAxisLineLength + 0.2f) * num;
		float rad = num3;
		float transformSizeOuter = Models.TransformSizeOuter;
		float num5 = 0.1f * num;
		float num6 = transformSizeOuter * num;
		float irad = num6 - num5;
		float orad = num6 + num5;
		float num7 = 0.15f * num;
		float irad2 = num2 - num7 * 0.75f;
		float orad2 = num2 + num7;
		Vector3 camrel = GetCamRelPosition();
		float camdist = camrel.Length();
		float hitd = float.MaxValue;
		GizmoAxis hitax = GizmoAxis.None;
		Vector3 hitx = Vector3.UnitX;
		Vector3 hity = Vector3.UnitY;
		Vector3 hitz = Vector3.UnitZ;
		GizmoMode gizmoMode = GizmoMode.None;
		if (GetCenterRayHit(rad, in ray, ref hitd, ref hitax))
		{
			gizmoMode = GizmoMode.Move;
		}
		for (int i = 0; i < 3; i++)
		{
			if (GetAxisRayHit(i, axrad, num3, axend, in ray, ref hitd, ref hitax))
			{
				gizmoMode = GizmoMode.Scale;
			}
			if (GetAxisRayHit(i, axrad, num4, axend2, in ray, ref hitd, ref hitax))
			{
				gizmoMode = GizmoMode.Move;
			}
			if (GetAxisRingRayHit(i, num, irad2, orad2, camdist, in ray, ref hitd, ref hitax, ref hitx, ref hity, ref hitz))
			{
				gizmoMode = GizmoMode.Rotate;
			}
		}
		if (hitax == GizmoAxis.None && EnableAxes == GizmoAxis.XYZ && GetCamFacingRingRayHit(irad, orad, in camrel, in ray, out var axx, out var axy, out var axz))
		{
			hitax = GizmoAxis.XYZ;
			gizmoMode = TransformOuterRingMode;
			hitx = axx;
			hity = axy;
			hitz = axz;
		}
		if (gizmoMode == GizmoMode.Scale && ScaleLockXY)
		{
			hitax = LockScaleXYAxes(hitax);
		}
		if (input.MouseControlDisabled)
		{
			hitax = GizmoAxis.None;
			gizmoMode = GizmoMode.None;
		}
		HoveredAxis = hitax;
		HoveredMode = gizmoMode;
		if (HoveredAxis != GizmoAxis.None && input.MouseControlLBJustPressed)
		{
			IsDragging = true;
			OnOperationBegin?.Invoke(this, EventArgs.Empty);
		}
		if (IsDragging && !WasDragging)
		{
			DraggedMode = HoveredMode;
			switch (DraggedMode)
			{
			case GizmoMode.Move:
				MoveDragStart(in ray);
				break;
			case GizmoMode.Scale:
				ScaleDragStart(in ray);
				break;
			case GizmoMode.Rotate:
				RotateDragStart(in ray, in hitx, in hity, in hitz);
				break;
			case (GizmoMode)3:
				break;
			}
		}
		else if (IsDragging)
		{
			switch (DraggedMode)
			{
			case GizmoMode.Move:
				MoveDragContinue(in ray);
				break;
			case GizmoMode.Scale:
				ScaleDragContinue(in ray);
				break;
			case GizmoMode.Rotate:
				RotateDragContinue(in ray);
				break;
			case (GizmoMode)3:
				break;
			}
		}
		else
		{
			DraggedAxis = GizmoAxis.None;
			DraggedMode = GizmoMode.None;
		}
	}

	private void MoveDragStart(in Ray ray)
	{
		DraggedAxis = HoveredAxis;
		DragStartPosition = Position;
		DragStartOrientationInv = OrientationInv;
		DraggedAxisDir = Axes[0];
		DraggedAxisSideDir = Axes[1];
		switch (DraggedAxis)
		{
		case GizmoAxis.XZ:
			DraggedAxisSideDir = Axes[2];
			break;
		case GizmoAxis.YZ:
			DraggedAxisDir = Axes[1];
			DraggedAxisSideDir = Axes[2];
			break;
		case GizmoAxis.Y:
			DraggedAxisDir = Axes[1];
			break;
		case GizmoAxis.Z:
			DraggedAxisDir = Axes[2];
			break;
		}
		GizmoAxis draggedAxis = DraggedAxis;
		if ((uint)(draggedAxis - 1) <= 1u || draggedAxis == GizmoAxis.Z)
		{
			DraggedAxisSideDir = GetAxisSideDir(DraggedAxis, in ray);
		}
		if (DraggedAxis == GizmoAxis.XYZ)
		{
			Matrix4x4 viewInvMatrix = Projection.Params.ViewInvMatrix;
			DraggedAxisDir = OrientationInv.Multiply(viewInvMatrix.Row1().XYZ());
			DraggedAxisSideDir = OrientationInv.Multiply(viewInvMatrix.Row2().XYZ());
		}
		bool planeRayHit = GetPlaneRayHit(in DraggedAxisDir, in DraggedAxisSideDir, in ray, out DragStartVec);
		if (HoveredAxis == GizmoAxis.None || !planeRayHit)
		{
			IsDragging = false;
		}
	}

	private void MoveDragContinue(in Ray ray)
	{
		if (!GetPlaneRayHit(in DraggedAxisDir, in DraggedAxisSideDir, in ray, out var pos))
		{
			return;
		}
		Vector3 b = pos - DragStartVec;
		switch (DraggedAxis)
		{
		case GizmoAxis.X:
			b.Y = 0f;
			b.Z = 0f;
			break;
		case GizmoAxis.Y:
			b.X = 0f;
			b.Z = 0f;
			break;
		case GizmoAxis.Z:
			b.X = 0f;
			b.Y = 0f;
			break;
		}
		if (b.Length() < 10000f)
		{
			Vector3 position = Position;
			// Grid snapping: only the axes this drag actually moves along are snapped.
			Vector3 pos2 = EditorSnapping.SnapMove(DragStartPosition, b, Orientation,
				TransformSpace == EditorTransformSpace.ObjectSpace, SnapMoveStep, b.X != 0f, b.Y != 0f, b.Z != 0f);
			if (pos2 != position)
			{
				SetTransform(in pos2, GetScaleForPosition(in pos2));
			}
			OnMoveOperation?.Invoke(position, pos2);
		}
	}

	private void ScaleDragStart(in Ray ray)
	{
		DraggedAxis = HoveredAxis;
		DragScale = SelectionScale;
		DragStartScale = DragScale;
		DragStartPosition = Position;
		DragStartOrientationInv = OrientationInv;
		DraggedAxisDir = Axes[0];
		DraggedAxisSideDir = Axes[1];
		switch (DraggedAxis)
		{
		case GizmoAxis.XZ:
			DraggedAxisSideDir = Axes[2];
			break;
		case GizmoAxis.YZ:
			DraggedAxisDir = Axes[1];
			DraggedAxisSideDir = Axes[2];
			break;
		case GizmoAxis.Y:
			DraggedAxisDir = Axes[1];
			break;
		case GizmoAxis.Z:
			DraggedAxisDir = Axes[2];
			break;
		}
		GizmoAxis draggedAxis = DraggedAxis;
		if ((uint)(draggedAxis - 1) <= 1u || draggedAxis == GizmoAxis.Z)
		{
			DraggedAxisSideDir = GetAxisSideDir(DraggedAxis, in ray);
		}
		if (DraggedAxis == GizmoAxis.XYZ)
		{
			float num = Math.Abs(Vector3.Dot(ray.Direction, Vector3.UnitY));
			float num2 = Math.Abs(Vector3.Dot(ray.Direction, Vector3.UnitZ));
			DraggedAxisDir = Vector3.Normalize(Vector3.Cross(ray.Direction, (num > num2) ? Vector3.UnitY : Vector3.UnitZ));
			DraggedAxisSideDir = Vector3.Normalize(Vector3.Cross(ray.Direction, DraggedAxisDir));
		}
		bool planeRayHit = GetPlaneRayHit(in DraggedAxisDir, in DraggedAxisSideDir, in ray, out DragStartVec);
		if (HoveredAxis == GizmoAxis.None || !planeRayHit)
		{
			IsDragging = false;
		}
	}

	private void ScaleDragContinue(in Ray ray)
	{
		if (!GetPlaneRayHit(in DraggedAxisDir, in DraggedAxisSideDir, in ray, out var pos))
		{
			return;
		}
		Vector3 vector = pos - DragStartVec;
		switch (DraggedAxis)
		{
		case GizmoAxis.X:
			vector.Y = 0f;
			vector.Z = 0f;
			break;
		case GizmoAxis.Y:
			vector.X = 0f;
			vector.Z = 0f;
			break;
		case GizmoAxis.Z:
			vector.X = 0f;
			vector.Y = 0f;
			break;
		}
		float num = Math.Max(DragStartVec.Length(), 0.0001f);
		float num2 = Math.Max((DragStartVec + vector).Length(), 0.001f) / num;
		if (vector.Length() < 10000f)
		{
			Vector3 vector2 = Vector3.One;
			switch (DraggedAxis)
			{
			case GizmoAxis.X:
				vector2 = new Vector3(num2, 1f, 1f);
				break;
			case GizmoAxis.Y:
				vector2 = new Vector3(1f, num2, 1f);
				break;
			case GizmoAxis.Z:
				vector2 = new Vector3(1f, 1f, num2);
				break;
			case GizmoAxis.XY:
				vector2 = new Vector3(num2, num2, 1f);
				break;
			case GizmoAxis.YZ:
				vector2 = new Vector3(1f, num2, num2);
				break;
			case GizmoAxis.XZ:
				vector2 = new Vector3(num2, 1f, num2);
				break;
			case GizmoAxis.XYZ:
				vector2 = new Vector3(num2);
				break;
			}
			Vector3 vector3 = DragStartScale * vector2;
			Vector3 dragScale = DragScale;
			DragScale = vector3;
			OnScaleOperation?.Invoke(dragScale, vector3);
		}
	}

	private void RotateDragStart(in Ray ray, in Vector3 axis, in Vector3 side1, in Vector3 side2)
	{
		DraggedAxis = HoveredAxis;
		DragStartPosition = Position;
		DragStartOrientation = Orientation;
		DragStartOrientationInv = OrientationInv;
		DragStartSelOrientation = SelectionOrientation;
		DraggedAxisDir = axis;
		DraggedAxisSideDir1 = side1;
		DraggedAxisSideDir2 = side2;
		bool planeRayHit = GetPlaneRayHit(in DraggedAxisSideDir1, in DraggedAxisSideDir2, in ray, out DragStartVec);
		if (HoveredAxis == GizmoAxis.None || !planeRayHit)
		{
			IsDragging = false;
		}
	}

	private void RotateDragContinue(in Ray ray)
	{
		if (GetPlaneRayHit(in DraggedAxisSideDir1, in DraggedAxisSideDir2, in ray, out var pos))
		{
			_ = pos - DragStartVec;
			Vector3 v = Vector3.Normalize(pos);
			Vector3 v2 = Vector3.Normalize(DragStartVec);
			float num = AngleOnAxes(in v, in DraggedAxisSideDir1, in DraggedAxisSideDir2);
			float num2 = AngleOnAxes(in v2, in DraggedAxisSideDir1, in DraggedAxisSideDir2);
			float angle = SnapAngle(num - num2);
			Quaternion quaternion = Quaternion.CreateFromAxisAngle(DraggedAxisDir, angle);
			Quaternion orientation = Quaternion.Normalize(Quaternion.Multiply(DragStartOrientation, quaternion));
			Quaternion orientation2 = Orientation;
			if (orientation != orientation2)
			{
				SetOrientation(in orientation);
			}
			if (TransformSpace == EditorTransformSpace.WorldSpace)
			{
				orientation = Quaternion.Normalize(Quaternion.Multiply(quaternion, DragStartSelOrientation));
			}
			OnRotateOperation?.Invoke(orientation2, orientation);
		}
	}

	public override void RenderThreadSync()
	{
		Models.RenderThreadSync(Mode, HoveredAxis, DraggedAxis, HoveredMode, DraggedMode);
	}

	private void UpdateCamFacingTransform()
	{
		Camera camera = Camera;
		if (camera != null)
		{
			Vector3 vector = Vector3.Normalize(GetCamRelPosition());
			Vector3 up = Vector3.Cross(vector, Vector3.Normalize(camera.ViewInvQuaternion.Multiply(Vector3.UnitX)));
			Quaternion orientation = Quaternion.Inverse(QuaternionExt.LookAtRH(Vector3.Zero, vector, up));
			Models.CamFacingEntity.SetTransform(Position, in orientation, Scale);
		}
	}

	private Vector3 GetPositionInCameraLevel(in Vector3 pos)
	{
		Level level = Level;
		if (level == null)
		{
			return pos;
		}
		Level level2 = Camera?.CurrentLevel;
		if (level2 == null)
		{
			return pos;
		}
		if (level2 == level)
		{
			return pos;
		}
		return level.TransformTo(in pos, level2);
	}

	private Vector3 GetPositionInGizmoLevel(in Vector3 pos)
	{
		Level level = Level;
		if (level == null)
		{
			return pos;
		}
		Level level2 = Camera?.CurrentLevel;
		if (level2 == null)
		{
			return pos;
		}
		if (level2 == level)
		{
			return pos;
		}
		return level2.TransformTo(in pos, level);
	}

	private Vector3 GetCamRelPosition()
	{
		return Position - GetPositionInGizmoLevel(in Camera.Position);
	}

	private Vector3 GetScaleForPosition(in Vector3 pos)
	{
		if (Level == null)
		{
			return Vector3.One;
		}
		Camera camera = Camera;
		if (camera == null)
		{
			return Vector3.One;
		}
		return new Vector3(camera.PixelSizeToWorldSize(PixelSize, GetPositionInCameraLevel(in pos)));
	}

	private bool GetAxisRayHit(int i, float axrad, float axstart, float axend, in Ray ray, ref float hitd, ref GizmoAxis hitax)
	{
		Vector3 vector = Sides1[i] * axrad + Sides2[i] * axrad;
		BoundingBox box = new BoundingBox
		{
			Minimum = Axes[i] * axstart - vector,
			Maximum = Axes[i] * axend + vector
		};
		if (ray.Intersects(ref box, out float distance) && distance < hitd)
		{
			hitd = distance;
			hitax = (GizmoAxis)(1 << i);
			return true;
		}
		return false;
	}

	private bool GetPlaneRayHit(in Vector3 ax1, in Vector3 ax2, in Ray ray, out Vector3 pos)
	{
		Vector3 vector = Vector3.Cross(ax1, ax2);
		Plane plane = new Plane(vector, 0f);
		if (ray.Intersects(ref plane, out pos))
		{
			return true;
		}
		plane = new Plane(-vector, 0f);
		if (ray.Intersects(ref plane, out pos))
		{
			return true;
		}
		pos = Vector3.Zero;
		return false;
	}

	private bool GetCenterRayHit(float rad, in Ray ray, ref float hitd, ref GizmoAxis hitax)
	{
		BoundingSphere sphere = new BoundingSphere(Vector3.Zero, rad);
		if (ray.Intersects(ref sphere, out float distance) && distance < hitd)
		{
			hitd = distance;
			hitax = GizmoAxis.XYZ;
			return true;
		}
		return false;
	}

	private bool GetAxisRingRayHit(int i, float size, float irad, float orad, float camdist, in Ray ray, ref float hitd, ref GizmoAxis hitax, ref Vector3 hitx, ref Vector3 hity, ref Vector3 hitz)
	{
		float num = -0.25f;
		GizmoAxis gizmoAxis = (GizmoAxis)(1 << i);
		if ((gizmoAxis & EnableAxes) == 0)
		{
			return false;
		}
		if (GetPlaneRayHit(in Sides1[i], in Sides2[i], in ray, out var pos))
		{
			float num2 = (pos - ray.Position).Length();
			if ((camdist - num2) / size < num)
			{
				return false;
			}
			float num3 = pos.Length();
			if (num3 > irad && num3 < orad && num2 < hitd)
			{
				hitd = num2;
				hitax = gizmoAxis;
				hitx = Axes[i];
				hity = Sides1[i];
				hitz = Sides2[i];
				return true;
			}
		}
		return false;
	}

	private bool GetCamFacingRingRayHit(float irad, float orad, in Vector3 camrel, in Ray ray, out Vector3 axx, out Vector3 axy, out Vector3 axz)
	{
		axx = Vector3.Normalize(OrientationInv.Multiply(in camrel));
		float num = Math.Abs(Vector3.Dot(axx, Vector3.UnitY));
		float num2 = Math.Abs(Vector3.Dot(axx, Vector3.UnitZ));
		axy = Vector3.Normalize(Vector3.Cross(axx, (num > num2) ? Vector3.UnitY : Vector3.UnitZ));
		axz = Vector3.Normalize(Vector3.Cross(axx, axy));
		if (GetPlaneRayHit(in axy, in axz, in ray, out var pos))
		{
			float num3 = pos.Length();
			if (num3 > irad && num3 < orad)
			{
				return true;
			}
		}
		return false;
	}

	private int GetAxisIndex(GizmoAxis axis)
	{
		return axis switch
		{
			GizmoAxis.Y => 1, 
			GizmoAxis.Z => 2, 
			_ => 0, 
		};
	}

	private Vector3 GetAxisSideDir(GizmoAxis axis, in Ray ray)
	{
		int axisIndex = GetAxisIndex(axis);
		int num = 0;
		float num2 = float.MaxValue;
		for (int i = 0; i < 3; i++)
		{
			if (i != axisIndex)
			{
				float num3 = Math.Abs(Vector3.Dot(ray.Direction, Axes[i]));
				if (num3 < num2)
				{
					num2 = num3;
					num = i;
				}
			}
		}
		return Axes[num];
	}

	private float AngleOnAxes(in Vector3 v, in Vector3 ax1, in Vector3 ax2)
	{
		float x = Vector3.Dot(v, ax1);
		return MathF.Atan2(Vector3.Dot(v, ax2), x);
	}

	private float SnapAngle(float a)
	{
		// Rounds to the nearest step on both sides of zero (the previous modulo truncated negative angles).
		return EditorSnapping.SnapAngle(a, SnapAngleDegrees);
	}

	private GizmoAxis LockScaleXYAxes(GizmoAxis axis)
	{
		switch (axis)
		{
		case GizmoAxis.X:
		case GizmoAxis.Y:
			return GizmoAxis.XY;
		case GizmoAxis.XZ:
		case GizmoAxis.YZ:
			return GizmoAxis.XYZ;
		default:
			return axis;
		}
	}
}
