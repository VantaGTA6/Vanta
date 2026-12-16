using System;
using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuUtilities;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Physics.Characters;

public class Character : Entity
{
	public CharacterControllers Characters;

	public float CapsuleRadius = 0.5f;

	public float CapsuleLength = 1f;

	public float Mass = 100f;

	public float MaximumSlope = 1.0995574f;

	public float MaximumVerticalForce = 10000f;

	public float MaximumHorizontalForce = 2000f;

	public float MinimumSupportDepth = -0.002f;

	public float MinimumSupportContinuationDepth = -0.02f;

	public float JumpVelocity = 6f;

	public float MoveVelocity = 4f;

	public float SprintVelocity = 7f;

	public float AirControlForceScale = 0.2f;

	public float AirControlSpeedScale = 0.2f;

	public float JetpackAccel = 10f;

	public float JetpackRollDamping = 10f;

	public float JetpackLinearDamping = 1f;

	public float GravityCorrectionSpeed = 2f;

	public bool GravityCorrection = true;

	public Vector3 LocalUp = Vector3.UnitY;

	public Vector3 ViewDirection = Vector3.UnitY;

	public Vector3 RotationInput;

	public Vector3 MovementInput;

	public Vector2 MovementDirection;

	public bool TryJump;

	public bool Sprint;

	public bool Jetpack;

	public Character(bool createPiece = true)
	{
		Name = "Character";
		PhysicsType = PhysicsObjectType.Dynamic;
		DisableMouseSelect = true;
		if (createPiece)
		{
			CreatePiece();
		}
	}

	private void CreatePiece()
	{
		float capsuleRadius = CapsuleRadius;
		float capsuleLength = CapsuleLength;
		Shape shape = Shape.CreateCapsule(4, invert: false, capsuleRadius, capsuleLength, recenter: true);
		Collider collider = new Collider(ColliderType.Capsule)
		{
			PartSize = new Vector3(capsuleRadius, capsuleLength, 0f),
			Mass = Mass,
			BodyInertia = new BodyInertia
			{
				InverseMass = 1f / Mass
			},
			Continuity = ContinuousDetection.Passive,
			SleepThreshold = capsuleRadius * 0.02f
		};
		Piece piece = new Piece(shape)
		{
			Collider = collider
		};
		shape.Enabled = false;
		Light light = Light.CreatePoint(new Vector3(0f, 1f, 0f), Vector3.One, 1f, 5f, 5f);
		light.Entity = this;
		SetLights(light);
		EnableLights(enable: false);
		SetPiece(piece);
		UpdateBounds();
	}

	public void UpdateCharacterGoals(float elapsed)
	{
		LevelPhysics levelPhysics = Level?.PhysicsSim;
		if (levelPhysics == null || Characters == null || Characters != levelPhysics.Characters || PhysicsHandle < 0)
		{
			return;
		}
		MovementDirection = MovementInput.XY();
		float num = MovementDirection.LengthSquared();
		if (num > 0f)
		{
			MovementDirection /= MathF.Sqrt(num);
		}
		Vector3 gravityVec = levelPhysics.GravityVec;
		float num2 = gravityVec.Length();
		BodyHandle bodyHandle = new BodyHandle(PhysicsHandle);
		ref CharacterController characterByBodyHandle = ref Characters.GetCharacterByBodyHandle(bodyHandle);
		characterByBodyHandle.TryJump |= TryJump;
		BodyReference bodyReference = new BodyReference(bodyHandle, Characters.Simulation.Bodies);
		bool flag = (!characterByBodyHandle.Supported && Jetpack) || num2 < 3f;
		bool flag2 = false;
		if (GravityCorrection && num2 != 0f)
		{
			Vector3 vector = -gravityVec.GetSafeNormal(default(Vector3));
			QuaternionEx.Transform(characterByBodyHandle.LocalUp, bodyReference.Pose.Orientation, out var result);
			float num3 = Vector3.Dot(vector, result);
			if (num3 < 1f)
			{
				float num4 = FloatUtil.Saturate(elapsed * GravityCorrectionSpeed);
				Vector3 safeNormal = Vector3.Cross(vector, result).GetSafeNormal(default(Vector3));
				float value = MathF.Acos(num3);
				float num5 = (float)Math.Sign(value) * Math.Min(Math.Abs(value) * num4, num4);
				if (safeNormal != Vector3.Zero && float.IsNormal(num5))
				{
					Quaternion quaternion = Quaternion.CreateFromAxisAngle(safeNormal, 0f - num5);
					bodyReference.Pose.Orientation = quaternion * bodyReference.Pose.Orientation;
					flag2 = true;
				}
			}
		}
		float num6 = (Sprint ? SprintVelocity : MoveVelocity);
		Vector2 vector2 = MovementDirection * num6;
		if (!bodyReference.Awake && (((characterByBodyHandle.TryJump && characterByBodyHandle.Supported) | flag | flag2) || vector2 != characterByBodyHandle.TargetVelocity || (vector2 != Vector2.Zero && characterByBodyHandle.ViewDirection != ViewDirection)))
		{
			Characters.Simulation.Awakener.AwakenBody(characterByBodyHandle.BodyHandle);
		}
		characterByBodyHandle.TargetVelocity = vector2;
		characterByBodyHandle.ViewDirection = ViewDirection;
		if (flag)
		{
			Vector3 safeNormal2 = MovementInput.GetSafeNormal(default(Vector3));
			QuaternionEx.Transform(characterByBodyHandle.LocalUp, bodyReference.Pose.Orientation, out var result2);
			Vector3 viewDirection = characterByBodyHandle.ViewDirection;
			Vector3 vector3 = Vector3.Cross(viewDirection, result2);
			Vector3 vector4 = (safeNormal2.X * vector3 + safeNormal2.Y * viewDirection + safeNormal2.Z * result2) * (JetpackAccel * elapsed) - gravityVec * elapsed;
			bodyReference.Velocity.Linear *= 1f - FloatUtil.Saturate(elapsed * JetpackLinearDamping);
			bodyReference.Velocity.Linear += vector4;
			if (RotationInput.Z != 0f)
			{
				Vector3 safeNormal3 = Vector3.Cross(result2, vector3).GetSafeNormal(default(Vector3));
				bodyReference.Velocity.Angular += safeNormal3 * RotationInput.Z;
			}
			else
			{
				bodyReference.Velocity.Angular *= 1f - FloatUtil.Saturate(elapsed * JetpackRollDamping);
			}
		}
		else if (!characterByBodyHandle.Supported && num > 0f)
		{
			QuaternionEx.Transform(characterByBodyHandle.LocalUp, bodyReference.Pose.Orientation, out var result3);
			Vector3 vector5 = Vector3.Cross(characterByBodyHandle.ViewDirection, result3);
			float num7 = vector5.LengthSquared();
			if (num7 > 1E-10f)
			{
				vector5 /= MathF.Sqrt(num7);
				Vector3 vector6 = Vector3.Cross(result3, vector5);
				Vector3 vector7 = vector5 * MovementDirection.X + vector6 * MovementDirection.Y;
				float num8 = Vector3.Dot(bodyReference.Velocity.Linear, vector7);
				float num9 = bodyReference.LocalInertia.InverseMass * characterByBodyHandle.MaximumHorizontalForce * AirControlForceScale * elapsed;
				float y = num6 * AirControlSpeedScale;
				float num10 = MathF.Min(num8 + num9, y);
				float num11 = MathF.Max(0f, num10 - num8);
				bodyReference.Velocity.Linear += vector7 * num11;
			}
		}
	}
}
