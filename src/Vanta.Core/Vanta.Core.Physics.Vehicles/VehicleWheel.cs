using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Physics.Vehicles;

public class VehicleWheel
{
	public Vehicle Owner;

	public Collider Collider;

	public Constraint DriveMotor;

	public Constraint SteerHinge;

	public Constraint[] Suspension;

	public Constraint[] SuspensionExtra;

	public VehicleSuspensionType SuspensionType;

	public bool IsBrakeWheel;

	public bool IsDriveWheel;

	public bool IsSteerWheel;

	public Vector3 RestPosition;

	public Vector3 SuspensionPivot;

	public float SuspensionLimitLower;

	public float SuspensionLimitUpper;

	public float SuspensionStrengthMult = 1f;

	public float SuspensionSwayBarMult = 1f;

	public float DriveForceMult = 1f;

	public float BrakeForceMult = 1f;

	public float HandbrakeForceMult = 1f;

	public VehicleWheel()
	{
	}

	public VehicleWheel(Vehicle owner, Collider collider)
	{
		Owner = owner;
		Collider = collider;
	}

	public VehicleWheel(Vehicle owner, Collider collider, Collider parent, VehicleWheel pairWith, EntityVehicleWheelDef def)
	{
		Owner = owner;
		Collider = collider;
		SuspensionType = def.Suspension;
		IsBrakeWheel = def.BrakeWheel;
		IsDriveWheel = def.DriveWheel;
		IsSteerWheel = def.SteerWheel;
		SuspensionLimitUpper = def.SuspensionLimitUpper;
		SuspensionLimitLower = def.SuspensionLimitLower;
		SuspensionStrengthMult = def.SuspensionStrengthMult;
		SuspensionSwayBarMult = def.SuspensionSwayBarMult;
		DriveForceMult = def.DriveForceMult;
		BrakeForceMult = def.BrakeForceMult;
		HandbrakeForceMult = def.HandbrakeForceMult;
		RestPosition = def.RestPosition;
		SuspensionPivot = def.SuspensionPivot;
		if (Owner == null || Collider == null)
		{
			return;
		}
		collider.BodyFriction = Owner.WheelFriction;
		collider.BodySpringFrequency = Owner.WheelSpringFrequency;
		collider.BodySpringDampingRatio = Owner.WheelSpringDamping;
		collider.BodyMaxRecoveryVelocity = Owner.WheelMaxRecoveryVelocity;
		bool flag = RestPosition.X > 0f;
		CreateDriveMotor(flag);
		if (SuspensionType == VehicleSuspensionType.Simple)
		{
			CreateSimpleSuspension();
			if (flag)
			{
				SteerHinge.AxisB = -SteerHinge.AxisB;
			}
		}
		else if (SuspensionType == VehicleSuspensionType.Wishbone)
		{
			CreateWishboneSuspension(parent, pairWith);
		}
		else if (SuspensionType == VehicleSuspensionType.FixedAxle)
		{
			CreateFixedAxleSuspension(parent, pairWith);
		}
		InitColliderConstraints();
	}

	protected void CreateSuspensionSprings(out Constraint comp, out Constraint rebound, out Constraint endstops)
	{
		comp = new Constraint
		{
			Type = ConstraintType.LinearAxisServo,
			AxisA = new Vector3(0f, 0f, 1f),
			OffsetA = RestPosition,
			SpringFrequency = Owner.SuspensionCompressFrequency * SuspensionStrengthMult,
			SpringDampingRatio = Owner.SuspensionCompressDamping * SuspensionStrengthMult
		};
		rebound = new Constraint
		{
			Type = ConstraintType.LinearAxisServo,
			AxisA = new Vector3(0f, 0f, 1f),
			OffsetA = RestPosition,
			TargetValue = SuspensionLimitLower,
			SpringFrequency = Owner.SuspensionReboundFrequency * SuspensionStrengthMult,
			SpringDampingRatio = Owner.SuspensionReboundDamping * SuspensionStrengthMult
		};
		endstops = new Constraint
		{
			Type = ConstraintType.LinearAxisLimit,
			OffsetA = RestPosition,
			AxisA = new Vector3(0f, 0f, 1f),
			MinValue = SuspensionLimitLower,
			MaxValue = SuspensionLimitUpper,
			SpringFrequency = Owner.SuspensionSolidFrequency,
			SpringDampingRatio = Owner.SuspensionSolidDamping
		};
	}

	protected void CreateSwayBars(Collider chassis, VehicleWheel other, out Constraint swaybarl, out Constraint swaybarr)
	{
		swaybarl = new Constraint
		{
			Type = ConstraintType.LinearAxisBalance,
			AxisA = new Vector3(0f, 0f, 1f),
			TargetValue = Owner.SuspensionSwayBarTarget,
			SpringFrequency = Owner.SuspensionSwayBarFrequency * SuspensionSwayBarMult,
			SpringDampingRatio = Owner.SuspensionSwayBarDamping * SuspensionSwayBarMult,
			Targets = new Collider[3] { chassis, other.Collider, Collider }
		};
		swaybarr = new Constraint
		{
			Type = ConstraintType.LinearAxisBalance,
			AxisA = new Vector3(0f, 0f, 1f),
			TargetValue = Owner.SuspensionSwayBarTarget,
			SpringFrequency = Owner.SuspensionSwayBarFrequency * SuspensionSwayBarMult,
			SpringDampingRatio = Owner.SuspensionSwayBarDamping * SuspensionSwayBarMult,
			Targets = new Collider[3] { chassis, Collider, other.Collider }
		};
	}

	public void CreateDriveMotor(bool reversed = false)
	{
		DriveMotor = new Constraint
		{
			IsDynamic = true,
			Type = ConstraintType.AngularAxisMotor,
			ParentIsB = true,
			AxisA = new Vector3(0f, reversed ? 1 : (-1), 0f)
		};
	}

	public void CreateSteerHinge(bool simple)
	{
		if (simple)
		{
			SteerHinge = new Constraint
			{
				IsDynamic = true,
				Type = ConstraintType.AngularHinge,
				AxisA = new Vector3(1f, 0f, 0f),
				AxisB = new Vector3(0f, 1f, 0f),
				SpringFrequency = Owner.SuspensionSolidFrequency,
				SpringDampingRatio = Owner.SuspensionSolidDamping
			};
		}
		else
		{
			SteerHinge = new Constraint
			{
				Type = ConstraintType.LinearAxisServo,
				AxisA = new Vector3(0f, 1f, 0f),
				OffsetA = RestPosition,
				OffsetB = new Vector3(0f, Math.Abs(RestPosition.X), 0f),
				SpringFrequency = Owner.SuspensionSolidFrequency,
				SpringDampingRatio = Owner.SuspensionSolidDamping,
				IsDynamic = true
			};
		}
	}

	public void CreateSimpleSuspension()
	{
		if (Owner != null)
		{
			CreateSteerHinge(simple: true);
			CreateSuspensionSprings(out var comp, out var rebound, out var endstops);
			Constraint constraint = new Constraint
			{
				Type = ConstraintType.PointOnLineServo,
				AxisA = new Vector3(0f, 0f, -1f),
				OffsetA = RestPosition + new Vector3(0f, 0f, SuspensionLimitUpper),
				SpringFrequency = Owner.SuspensionSolidFrequency,
				SpringDampingRatio = Owner.SuspensionSolidDamping
			};
			Suspension = new Constraint[4] { comp, rebound, endstops, constraint };
			SuspensionType = VehicleSuspensionType.Simple;
		}
	}

	public void CreateWishboneSuspension(Collider chassis, VehicleWheel other, float rollCentreOffset = 2f)
	{
		CreateSteerHinge(simple: false);
		CreateSuspensionSprings(out var comp, out var rebound, out var endstops);
		Constraint constraint = new Constraint
		{
			Type = ConstraintType.LinearAxisServo,
			AxisA = new Vector3(0f, 1f, 0f),
			OffsetA = RestPosition,
			SpringFrequency = Owner.SuspensionSolidFrequency,
			SpringDampingRatio = Owner.SuspensionSolidDamping
		};
		Constraint constraint2 = new Constraint
		{
			Type = ConstraintType.DistanceServo,
			OffsetA = SuspensionPivot,
			TargetValue = (RestPosition - SuspensionPivot).Length(),
			SpringFrequency = Owner.SuspensionSolidFrequency,
			SpringDampingRatio = Owner.SuspensionSolidDamping
		};
		Constraint constraint3 = new Constraint
		{
			Type = ConstraintType.LinearAxisServo,
			AxisA = new Vector3(0f, 0f, 1f),
			OffsetA = new Vector3(0f, RestPosition.Y, RestPosition.Z),
			OffsetB = new Vector3(0f, Math.Abs(RestPosition.X * rollCentreOffset), 0f),
			SpringFrequency = Owner.SuspensionSolidFrequency,
			SpringDampingRatio = Owner.SuspensionSolidDamping
		};
		Constraint constraint4 = new Constraint
		{
			Type = ConstraintType.LinearAxisLimit,
			AxisA = new Vector3(Math.Sign(RestPosition.X), 0f, 0f),
			OffsetA = SuspensionPivot,
			OffsetB = new Vector3(0f, 0f, 0f),
			MinValue = 0f,
			MaxValue = float.MaxValue,
			SpringFrequency = Owner.SuspensionSolidFrequency * 3.5f,
			SpringDampingRatio = Owner.SuspensionSolidDamping * 17f
		};
		Constraint constraint5 = new Constraint
		{
			Type = ConstraintType.SwingLimit,
			AxisA = new Vector3(Math.Sign(RestPosition.X), 0f, 0f),
			AxisB = new Vector3(0f, -1f, 0f),
			MinValue = 0.05f,
			SpringFrequency = Owner.SuspensionSolidFrequency * 3.5f,
			SpringDampingRatio = Owner.SuspensionSolidDamping * 17f
		};
		Suspension = new Constraint[8] { comp, rebound, endstops, constraint, constraint2, constraint3, constraint4, constraint5 };
		SuspensionType = VehicleSuspensionType.Wishbone;
		if (other != null && Owner.SuspensionSwayBarFrequency > 0f && Owner.SuspensionSwayBarDamping > 0f)
		{
			CreateSwayBars(chassis, other, out var swaybarl, out var swaybarr);
			SuspensionExtra = new Constraint[2] { swaybarl, swaybarr };
		}
	}

	public void CreateFixedAxleSuspension(Collider chassis, VehicleWheel other)
	{
		CreateSteerHinge(simple: false);
		CreateSuspensionSprings(out var comp, out var rebound, out var endstops);
		Constraint constraint = new Constraint
		{
			Type = ConstraintType.LinearAxisServo,
			AxisA = new Vector3(0f, 1f, 0f),
			OffsetA = RestPosition,
			SpringFrequency = Owner.SuspensionSolidFrequency,
			SpringDampingRatio = Owner.SuspensionSolidDamping
		};
		Constraint constraint2 = new Constraint
		{
			Type = ConstraintType.LinearAxisLimit,
			AxisA = new Vector3(Math.Sign(RestPosition.X), 0f, 0f),
			OffsetA = new Vector3(0f, RestPosition.Y, RestPosition.Z),
			OffsetB = new Vector3(0f, 0f, 0f),
			MinValue = Math.Abs(RestPosition.X) * 0.5f,
			MaxValue = Math.Abs(RestPosition.X),
			SpringFrequency = Owner.SuspensionSolidFrequency,
			SpringDampingRatio = Owner.SuspensionSolidDamping
		};
		Suspension = new Constraint[5] { comp, rebound, endstops, constraint, constraint2 };
		SuspensionType = VehicleSuspensionType.FixedAxle;
		if (other != null)
		{
			Constraint constraint3 = new Constraint();
			constraint3.Type = ConstraintType.DistanceServo;
			constraint3.TargetValue = (RestPosition - other.RestPosition).Length();
			constraint3.SpringFrequency = Owner.SuspensionSolidFrequency;
			constraint3.SpringDampingRatio = Owner.SuspensionSolidDamping;
			constraint3.Targets = new Collider[2] { Collider, other.Collider };
			Constraint constraint4 = constraint3;
			constraint3 = new Constraint();
			constraint3.Type = ConstraintType.LinearAxisLookAt;
			constraint3.AxisA = new Vector3(0f, 1f, 0f);
			constraint3.OffsetB = new Vector3(0f, Math.Abs(RestPosition.X), 0f);
			constraint3.OffsetC = new Vector3(0f, 0f, 0f);
			constraint3.SpringFrequency = Owner.SuspensionSolidFrequency;
			constraint3.SpringDampingRatio = Owner.SuspensionSolidDamping;
			constraint3.Targets = new Collider[3] { chassis, Collider, other.Collider };
			Constraint constraint5 = constraint3;
			constraint3 = new Constraint();
			constraint3.Type = ConstraintType.LinearAxisLookAt;
			constraint3.AxisA = new Vector3(0f, 1f, 0f);
			constraint3.OffsetB = new Vector3(0f, Math.Abs(RestPosition.X), 0f);
			constraint3.OffsetC = new Vector3(0f, 0f, 0f);
			constraint3.SpringFrequency = Owner.SuspensionSolidFrequency;
			constraint3.SpringDampingRatio = Owner.SuspensionSolidDamping;
			constraint3.Targets = new Collider[3] { chassis, other.Collider, Collider };
			Constraint constraint6 = constraint3;
			if (Owner.SuspensionSwayBarFrequency > 0f && Owner.SuspensionSwayBarDamping > 0f)
			{
				CreateSwayBars(chassis, other, out var swaybarl, out var swaybarr);
				SuspensionExtra = new Constraint[5] { constraint4, constraint5, constraint6, swaybarl, swaybarr };
			}
			else
			{
				SuspensionExtra = new Constraint[3] { constraint4, constraint5, constraint6 };
			}
		}
	}

	public void InitColliderConstraints()
	{
		if (Collider == null)
		{
			return;
		}
		int num = 0;
		if (DriveMotor != null)
		{
			num++;
		}
		if (SteerHinge != null)
		{
			num++;
		}
		if (Suspension != null)
		{
			num += Suspension.Length;
		}
		if (num == 0)
		{
			Collider.Constraints = null;
			return;
		}
		Constraint[] array = new Constraint[num];
		num = 0;
		if (DriveMotor != null)
		{
			array[num++] = DriveMotor;
		}
		if (SteerHinge != null)
		{
			array[num++] = SteerHinge;
		}
		if (Suspension != null)
		{
			for (int i = 0; i < Suspension.Length; i++)
			{
				array[num + i] = Suspension[i];
			}
		}
		Collider.Constraints = array;
	}

	public virtual void Update()
	{
		if (Owner == null || Collider == null)
		{
			return;
		}
		if (SteerHinge != null && IsSteerWheel && Owner.CurrentSteerAngleChanged)
		{
			bool flag = SteerHinge.Type == ConstraintType.AngularHinge;
			float angle = 0f;
			float currentSteerAngle = Owner.CurrentSteerAngle;
			float num = MathF.Abs(currentSteerAngle);
			if ((double)num > 1E-06)
			{
				float num2 = MathF.Sign(currentSteerAngle);
				float num3 = MathF.Abs(Owner.WheelBaseLength * MathF.Tan((float)Math.PI / 2f - num));
				float num4 = Collider.Position.X * num2;
				float num5 = Collider.Position.Y - Owner.SteeringCenterY;
				float num6 = (flag ? (num2 * (float)MathF.Sign(0f - num5)) : (0f - num2));
				angle = MathF.Atan(MathF.Abs(num5) / (num3 + num4)) * num6;
				angle = (angle + currentSteerAngle) * Owner.AckermanSteeringAmount - currentSteerAngle;
			}
			Vector3 v = (flag ? new Vector3(1f, 0f, 0f) : new Vector3(0f, 1f, 0f));
			Matrix3x3 matrix3x = Matrix3x3.RotationAxis(new Vector3(0f, 0f, 1f), angle);
			SteerHinge.AxisA = matrix3x.Transform(in v);
			SteerHinge.NeedsUpdate = true;
		}
		if (DriveMotor != null)
		{
			if (IsBrakeWheel && Owner.CurrentBrakeForceChanged)
			{
				DriveMotor.MotorMaximumForce = Owner.CurrentBrakeForce * BrakeForceMult;
				DriveMotor.TargetValue = 0f;
				DriveMotor.NeedsUpdate = true;
			}
			if (IsDriveWheel && (Owner.CurrentBrakeForceChanged || Owner.CurrentDriveSpeedChanged || Owner.CurrentDriveForceChanged))
			{
				DriveMotor.MotorMaximumForce = (Owner.HandBrake ? (Owner.BrakeForce * HandbrakeForceMult) : (Owner.CurrentDriveForce * DriveForceMult));
				DriveMotor.TargetValue = (Owner.HandBrake ? 0f : Owner.CurrentDriveSpeed);
				DriveMotor.NeedsUpdate = true;
			}
		}
	}
}
