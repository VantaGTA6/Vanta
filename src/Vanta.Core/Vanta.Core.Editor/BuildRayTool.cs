using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Editor;

public abstract class BuildRayTool : BuildTool
{
	protected float RayIntersectionDist = 30f;

	protected float RayNoHitDist = 3f;

	protected SceneRayIntersection RayIntersection = new SceneRayIntersection();

	protected Vector3 HitPosition = Vector3.Zero;

	protected Vector3 HitNormal = Vector3.UnitZ;

	protected Quaternion HitOrientation = Quaternion.Identity;

	protected Entity HitEntity;

	protected float HitDistance;

	protected bool HitSomething;

	protected bool HitVisible;

	protected bool AxisAlign;

	protected bool SnapBypass;

	protected bool CanHitInstances;

	protected bool FollowMouseInMenu;

	protected bool ShowPreviewWhenNoHit;

	protected bool EnableAxisAlign;

	protected bool EnableRotating;

	protected bool EnableSnapping;

	protected bool AutoEnableSnapping;

	protected Vector3 SnapOffset;

	protected float SnapDistance;

	protected float SnapDistanceApparent;

	protected float RotateAngle;

	protected float RotateAngleSnap = 5f;

	protected float RotateAngleStart;

	protected float RotateAngleAccum;

	protected float RotateSpeed = 100f;

	protected float RotateSpeedMultMax = 2f;

	public Entity Preview;

	public bool PreviewVisible;

	public bool LockPreviewInPlace;

	public BuildRayTool(BuildSystem bs, string id, string name, string desc)
		: base(bs, id, name, desc)
	{
		NeedsCrosshair = true;
	}

	public override void Reset()
	{
		HitEntity = null;
		RayIntersection.Reset();
		Preview = null;
		PreviewVisible = false;
		base.Reset();
	}

	public override void Unequip()
	{
		ShowPreview(show: false);
		base.Unequip();
	}

	public override void EditorUpdate(float elapsed)
	{
		RayIntersection.Reset();
		RayIntersection.CanHitInstances = CanHitInstances;
		if (Player == null)
		{
			return;
		}
		Player.GetAimingIntersection(RayIntersection, RayIntersectionDist, dynamicOnly: false, FollowMouseInMenu);
		InputManager input = Player.Input;
		if (input == null)
		{
			return;
		}
		AxisAlign = input.IsButtonPressed("ToolAxisAlign") && EnableAxisAlign;
		SnapBypass = input.IsButtonPressed("ToolSnapBypass");
		if (AutoEnableSnapping)
		{
			EnableSnapping = !SnapBypass;
		}
		if (EnableRotating)
		{
			InputBindingState overrideState = input.GetOverrideState("ToolRotateLeft");
			InputBindingState overrideState2 = input.GetOverrideState("ToolRotateRight");
			if (overrideState.ButtonPressed || overrideState2.ButtonPressed)
			{
				float num = MathF.Min(overrideState.ButtonHoldTime, RotateSpeedMultMax);
				float num2 = (MathF.Min(overrideState2.ButtonHoldTime, RotateSpeedMultMax) - num) * elapsed * RotateSpeed;
				RotateAngleAccum += num2;
				if (SnapBypass)
				{
					RotateAngle += num2;
				}
				else
				{
					if (overrideState.ButtonJustPressed)
					{
						RotateAngleAccum -= RotateAngleSnap;
					}
					if (overrideState2.ButtonJustPressed)
					{
						RotateAngleAccum += RotateAngleSnap;
					}
					RotateAngle = FloatUtil.QuantizeRound(RotateAngleStart + RotateAngleAccum, RotateAngleSnap);
				}
			}
			else
			{
				RotateAngleAccum = 0f;
				RotateAngleStart = RotateAngle;
			}
			if (input.IsButtonJustPressed("ToolAxisAlign"))
			{
				RotateAngle = (RotateAngleAccum = (RotateAngleStart = 0f));
			}
		}
		Ray ray = RayIntersection.Ray;
		float num3 = RayIntersection.CurrentHitDist;
		Vector3 hitPosition = RayIntersection.GetHitPosition();
		Vector3 hitnorm = RayIntersection.GetHitNormal();
		Entity currentHitEntity = RayIntersection.CurrentHitEntity;
		Mesh currentHitMesh = RayIntersection.CurrentHitMesh;
		bool flag = currentHitEntity != null;
		if (!flag)
		{
			num3 = RayNoHitDist;
			hitPosition = ray.Position + ray.Direction * num3;
			hitnorm = ray.Direction;
		}
		if (Vector3.Dot(hitnorm, ray.Direction) > 0f)
		{
			hitnorm = -hitnorm;
		}
		Quaternion hitOrientation = GetRayHitOrientation(in hitnorm, in ray.Direction, flag);
		if (flag)
		{
			hitPosition += hitnorm * SnapOffset.Z;
			if (EnableSnapping && currentHitMesh != null)
			{
				Vector3 pos = RayIntersection.GetLocalHitPosition();
				Vector3 norm = RayIntersection.GetLocalHitNormal();
				float snapDist = ((SnapDistance != 0f) ? SnapDistance : (SnapDistanceApparent * num3));
				if (currentHitMesh.TrySnapBox(in pos, in norm, in SnapOffset, snapDist, out var snapPos, out var snapOri))
				{
					Bone currentHitBone = RayIntersection.CurrentHitBone;
					if (currentHitBone != null)
					{
						new Transform(in currentHitBone.AnimTransform).TransformOut(snapPos, snapOri, out snapPos, out snapOri);
					}
					hitPosition = currentHitEntity.Position + currentHitEntity.Orientation.Multiply(in snapPos);
					hitOrientation = currentHitEntity.Orientation * snapOri;
				}
			}
		}
		if (RotateAngle != 0f)
		{
			hitOrientation *= Quaternion.CreateFromAxisAngle(Vector3.UnitZ, FloatUtil.DegToRad(RotateAngle));
		}
		HitEntity = currentHitEntity;
		HitDistance = num3;
		HitSomething = flag;
		HitPosition = hitPosition;
		HitNormal = hitnorm;
		HitOrientation = hitOrientation;
		HitVisible = HitSomething || ShowPreviewWhenNoHit;
		UpdateRayTool();
		RayIntersection.Reset();
	}

	protected virtual void UpdateRayTool()
	{
		if (!HitVisible)
		{
			ShowPreview(show: false);
			return;
		}
		ShowPreview(show: true);
		if (Preview != null && !LockPreviewInPlace)
		{
			Preview.SetTransform(in HitPosition, in HitOrientation);
		}
	}

	protected virtual Quaternion GetRayHitOrientation(in Vector3 hitnorm, in Vector3 raydir, bool hit)
	{
		if (AxisAlign)
		{
			return Quaternion.Identity;
		}
		Vector3 z = (hit ? hitnorm : Vector3.UnitZ);
		Vector3 x = ((MathF.Abs(Vector3.Dot(z, raydir)) > 0.99f) ? z.GetPerpVecNorm() : Vector3.Normalize(Vector3.Cross(raydir, z)));
		return QuaternionExt.CreateFromBasis(in x, Vector3.Normalize(Vector3.Cross(z, x)), in z);
	}

	protected virtual void ShowPreview(bool show)
	{
		if (show)
		{
			if (!PreviewVisible)
			{
				EnsurePreview();
				if (Preview != null)
				{
					BuildSystem.AddToWorld(Preview);
					PreviewVisible = true;
				}
			}
		}
		else if (PreviewVisible && Preview != null)
		{
			BuildSystem.RemoveFromWorld(Preview);
			PreviewVisible = false;
		}
	}

	protected virtual void EnsurePreview()
	{
		if (Preview == null)
		{
			CreatePreview();
			UpdatePreview();
		}
	}

	protected virtual void CreatePreview()
	{
	}

	protected virtual void UpdatePreview()
	{
	}
}
