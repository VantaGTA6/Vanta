using System;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;

namespace Vanta.Core.Engine;

public class Camera
{
	public Vector3 TargetRotation = Vector3.Zero;

	public Vector3 CurrentRotation = Vector3.Zero;

	public float TargetDistance = 1f;

	public float CurrentDistance = 1f;

	public float TargetFieldOfView = 1f;

	public float CurrentFieldOfView = 1f;

	public float ZoomCurrentTime;

	public float ZoomTargetTime = 2f;

	public float ZoomVelocity;

	public float ZoomSpeed = 0.1f;

	public int Width = 1920;

	public int Height = 1080;

	public bool IsAiming;

	public bool FieldOfViewUseSettings;

	public float FieldOfView = 1f;

	public float FieldOfViewWhenAiming = 0.5f;

	public float AspectRatio = 1.7777778f;

	public float ZNear = 0.0001f;

	public float ZFar = 1E+10f;

	public float CollisionsMaxDistance = 20f;

	public Entity FollowEntity;

	/// <summary>Takes the view over while it returns a pose (a cutscene's own camera).</summary>
	public Func<CutsceneCameraPose?> Override;

	public Level CurrentLevel;

	public Vector3 LocalLookAt = Vector3.UnitZ;

	public float VOffset;

	public bool UpdateProj = true;

	public bool IsMapView;

	public bool IsOrthographic;

	public float OrthographicSize = 20f;

	public float OrthographicTargetSize = 20f;

	public Matrix4x4 ProjMatrix = Matrix4x4.Identity;

	public Vector3 Position = Vector3.Zero;

	public Vector3 UpDirection = Vector3.UnitY;

	public Vector3 ViewDirection = Vector3.UnitZ;

	public Quaternion ViewQuaternion = Quaternion.Identity;

	public Quaternion ViewInvQuaternion = Quaternion.Identity;

	public Matrix4x4 ViewMatrix = Matrix4x4.Identity;

	public Matrix4x4 ViewInvMatrix = Matrix4x4.Identity;

	public Matrix4x4 ViewProjMatrix = Matrix4x4.Identity;

	public Matrix4x4 ViewProjInvMatrix = Matrix4x4.Identity;

	private object ControlSyncRoot = new object();

	public static Setting Smoothing = Settings.Register("Camera.Smoothing", SettingType.Float, 30f);

	public static Setting Collisions = Settings.Register("Camera.Collisions", SettingType.Bool, true);

	public static Setting FOVSetting = Settings.Register("Camera.FieldOfView", SettingType.Float, 1f);

	public static Setting FOVAimingSetting = Settings.Register("Camera.FieldOfViewAiming", SettingType.Float, 0.5f);

	public static Setting FOVSpeedSetting = Settings.Register("Camera.FieldOfViewSpeed", SettingType.Float, 15f);

	public void LoadFieldOfViewSettings()
	{
		FieldOfViewUseSettings = true;
		FieldOfView = FloatUtil.Clamp(FOVSetting.GetFloat(), 0.1f, 3f);
		FieldOfViewWhenAiming = FloatUtil.Clamp(FOVAimingSetting.GetFloat(), 0.01f, 3f);
		TargetFieldOfView = (IsAiming ? FieldOfViewWhenAiming : FieldOfView);
		CurrentFieldOfView = TargetFieldOfView;
	}

	public void SetFollowEntity(Entity e)
	{
		FollowEntity = e;
		if (CurrentLevel != e.Level)
		{
			CurrentLevel = e.Level;
		}
	}

	public void Update(float elapsed)
	{
		lock (ControlSyncRoot)
		{
			UpdateFollow(elapsed);
			UpdateProjMatrix();
			ViewProjMatrix = Matrix4x4.Multiply(ViewMatrix, ProjMatrix);
			ViewProjInvMatrix = Matrix4x4Ext.Invert(in ViewProjMatrix);
		}
	}

	private void UpdateFollow(float elapsed)
	{
		Vector3 b = Vector3.UnitY;
		if (TargetRotation.Y > 1.55f)
		{
			TargetRotation.Y = 1.55f;
		}
		if (TargetRotation.Y < -1.55f)
		{
			TargetRotation.Y = -1.55f;
		}
		float num = Smoothing.GetFloat();
		float num2 = ((num == 0f) ? 1f : Math.Min(num * elapsed, 1f));
		CurrentRotation = FloatUtil.WrapAngles(CurrentRotation + FloatUtil.AngleDiffs(TargetRotation, CurrentRotation) * num2);
		if (TargetDistance < 0.0001f)
		{
			TargetDistance = 0.0001f;
		}
		ZoomCurrentTime += elapsed;
		if (ZoomCurrentTime > ZoomTargetTime)
		{
			ZoomCurrentTime = ZoomTargetTime;
		}
		float num3 = ZoomCurrentTime / ZoomTargetTime;
		float num4 = TargetDistance - CurrentDistance;
		if (num3 < 1f && num4 > 0f)
		{
			float num5 = num3 * num3 * num3;
			num4 *= num5;
		}
		CurrentDistance += num4 * ZoomSpeed;
		if (IsOrthographic || IsMapView)
		{
			if (OrthographicTargetSize > 20000f)
			{
				OrthographicTargetSize = 20000f;
			}
			if (OrthographicTargetSize < 1f)
			{
				OrthographicTargetSize = 1f;
			}
			OrthographicSize += (OrthographicTargetSize - OrthographicSize) * num2;
			UpdateProj = true;
		}
		if (FieldOfViewUseSettings)
		{
			FieldOfView = FloatUtil.Clamp(FOVSetting.GetFloat(), 0.1f, 3f);
			FieldOfViewWhenAiming = FloatUtil.Clamp(FOVAimingSetting.GetFloat(), 0.01f, 3f);
		}
		TargetFieldOfView = (IsAiming ? FieldOfViewWhenAiming : FieldOfView);
		if (CurrentFieldOfView != TargetFieldOfView)
		{
			float num6 = FloatUtil.Saturate(elapsed * FOVSpeedSetting.GetFloat());
			CurrentFieldOfView += (TargetFieldOfView - CurrentFieldOfView) * num6;
			UpdateProj = true;
		}
		if (IsMapView)
		{
			Vector3 position = default;
			if (FollowEntity != null)
			{
				position = FollowEntity.Position;
			}
			LocalLookAt = Vector3.Zero;
			Position = position;
			ViewDirection = -Vector3.UnitZ;
			UpDirection = Vector3.UnitY;
		}
		else
		{
			Vector3 b2 = default;
			float num7 = MathF.Cos(CurrentRotation.Y);
			b2.X = (0f - MathF.Sin(0f - CurrentRotation.X)) * num7;
			b2.Z = (0f - MathF.Cos(0f - CurrentRotation.X)) * num7;
			b2.Y = MathF.Sin(CurrentRotation.Y);
			Vector3 b3 = new Vector3(0f, VOffset, 0f);
			Vector3 vector = default;
			if (FollowEntity != null)
			{
				b = FollowEntity.Orientation.Multiply(in b);
				b3 = FollowEntity.Orientation.Multiply(in b3);
				b2 = FollowEntity.Orientation.Multiply(in b2);
				vector = FollowEntity.Position;
			}
			float num8 = CurrentDistance;
			if (Collisions.GetBool() && CurrentLevel?.PhysicsSim != null)
			{
				Entity ignoreEntity = FollowEntity;
				if (FollowEntity is Player player)
				{
					ignoreEntity = player.Vehicle ?? player.Character ?? FollowEntity;
				}
				Ray ray = new Ray(vector + b3, b2);
				LevelPhysics.RaycastResult raycastResult = CurrentLevel.PhysicsSim.RayCast(in ray, CollisionsMaxDistance, ignoreEntity, ignoreDynamic: true);
				if (raycastResult.Hit)
				{
					float num9 = 0.1f;
					float val = Math.Max(0f, raycastResult.HitT - num9);
					num8 = Math.Min(num8, val);
				}
			}
			LocalLookAt = b2 * num8 + b3;
			Position = vector + LocalLookAt;
			ViewDirection = Vector3.Normalize(-b2);
			UpDirection = b;
		}
		if (Override?.Invoke() is { } pose)
		{
			Position = pose.Position;
			ViewDirection = Vector3.Transform(Vector3.UnitY, pose.Rotation);
			UpDirection = Vector3.Transform(Vector3.UnitZ, pose.Rotation);
			LocalLookAt = -ViewDirection;
			CurrentFieldOfView = FloatUtil.Clamp(pose.FieldOfView, 0.01f, 3f);
			UpdateProj = true;
		}
		ViewQuaternion = QuaternionExt.LookAtRH(Vector3.Zero, ViewDirection, UpDirection);
		ViewInvQuaternion = Quaternion.Inverse(ViewQuaternion);
		ViewMatrix = ViewQuaternion.ToMatrix();
		ViewInvMatrix = Matrix4x4Ext.Invert(in ViewMatrix);
		if (FollowEntity != null && FollowEntity.Level != CurrentLevel)
		{
			SetFollowEntity(FollowEntity);
		}
	}

	private void UpdateProjMatrix()
	{
		if (UpdateProj)
		{
			if (IsMapView)
			{
				ProjMatrix = Matrix4x4Ext.OrthoRH(AspectRatio * OrthographicSize, OrthographicSize, 3000f, 1f);
			}
			else if (IsOrthographic)
			{
				ProjMatrix = Matrix4x4Ext.OrthoRH(AspectRatio * OrthographicSize, OrthographicSize, ZFar, ZNear);
			}
			else
			{
				ProjMatrix = Matrix4x4Ext.PerspectiveFovRH(CurrentFieldOfView, AspectRatio, ZFar, ZNear);
			}
			UpdateProj = false;
		}
	}

	public void SetWindowSize(int w, int h)
	{
		lock (ControlSyncRoot)
		{
			Width = w;
			Height = h;
			AspectRatio = (float)Width / (float)Height;
			UpdateProj = true;
		}
	}

	public void Rotate(float x, float y)
	{
		lock (ControlSyncRoot)
		{
			TargetRotation.X = FloatUtil.WrapAngle(TargetRotation.X + x);
			TargetRotation.Y = FloatUtil.WrapAngle(TargetRotation.Y + y);
		}
	}

	public void Rotate(Vector3 v)
	{
		lock (ControlSyncRoot)
		{
			TargetRotation = FloatUtil.WrapAngles(TargetRotation + v);
		}
	}

	public void Zoom(float z)
	{
		lock (ControlSyncRoot)
		{
			float num;
			if (z > 0f)
			{
				num = 1f + z;
			}
			else
			{
				num = ((z < 0f) ? (1f / (1f - z)) : 1f);
			}
			float num2 = TargetDistance * num;
			if (!(num2 > 1E+26f) && float.IsRealNumber(num2))
			{
				TargetDistance = num2;
				OrthographicTargetSize *= num;
			}
		}
	}

	public float PixelSizeToWorldSize(float pixelSize, Vector3 position)
	{
		Vector3 v = position - Position;
		float num = 1f / (ViewProjMatrix.MultiplyW(in v).Z + ProjMatrix.M33) * ProjMatrix.M43;
		float num2 = pixelSize / (float)Height;
		float result = num2 * num;
		if (IsMapView || IsOrthographic)
		{
			result = num2 * OrthographicSize;
		}
		return result;
	}
}
