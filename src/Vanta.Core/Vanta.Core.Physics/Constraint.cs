using System.Numerics;
using System.Runtime.CompilerServices;
using BepuPhysics;
using BepuPhysics.Constraints;
using Vanta.Core.Numerics;
using Vanta.Core.Physics.Constraints;
using Vanta.Core.Utilities;

namespace Vanta.Core.Physics;

public class Constraint : MetaNode
{
	public ConstraintType Type;

	public bool IsDynamic;

	public bool NeedsUpdate;

	public bool ParentIsB;

	public Collider[] Targets;

	public Vector3 AxisA;

	public Vector3 AxisB;

	public Vector3 AxisC;

	public Vector3 OffsetA;

	public Vector3 OffsetB;

	public Vector3 OffsetC;

	public Quaternion BasisA;

	public Quaternion BasisB;

	public Vector4 TargetVector;

	public float TargetValue;

	public float MinValue;

	public float MaxValue;

	public float SpringFrequency = 30f;

	public float SpringDampingRatio = 1f;

	public float MotorMaximumForce;

	public float MotorDamping = 1000000f;

	public float ServoBaseSpeed;

	public float ServoMaximumSpeed = float.MaxValue;

	public float ServoMaximumForce = float.MaxValue;

	private Vector3 CenterOfMassOffsetA;

	private Vector3 OffsetAC => OffsetA - CenterOfMassOffsetA;

	private SpringSettings Spring => new SpringSettings
	{
		Frequency = SpringFrequency,
		DampingRatio = SpringDampingRatio
	};

	private MotorSettings Motor => new MotorSettings
	{
		MaximumForce = MotorMaximumForce,
		Damping = MotorDamping
	};

	private ServoSettings Servo => new ServoSettings
	{
		BaseSpeed = ServoBaseSpeed,
		MaximumSpeed = ServoMaximumSpeed,
		MaximumForce = ServoMaximumForce
	};

	private AngularAxisGearMotor AngularAxisGearMotor => new AngularAxisGearMotor
	{
		LocalAxisA = AxisA,
		VelocityScale = TargetValue,
		Settings = Motor
	};

	private AngularAxisMotor AngularAxisMotor => new AngularAxisMotor
	{
		LocalAxisA = AxisA,
		TargetVelocity = TargetValue,
		Settings = Motor
	};

	private AngularHinge AngularHinge => new AngularHinge
	{
		LocalHingeAxisA = AxisA,
		LocalHingeAxisB = AxisB,
		SpringSettings = Spring
	};

	private AngularMotor AngularMotor => new AngularMotor
	{
		TargetVelocityLocalA = TargetVector.XYZ(),
		Settings = Motor
	};

	private AngularServo AngularServo => new AngularServo
	{
		TargetRelativeRotationLocalA = TargetVector.ToQuaternion(),
		SpringSettings = Spring,
		ServoSettings = Servo
	};

	private AngularSwivelHinge AngularSwivelHinge => new AngularSwivelHinge
	{
		LocalSwivelAxisA = AxisA,
		LocalHingeAxisB = AxisB,
		SpringSettings = Spring
	};

	private AreaConstraint AreaConstraint => new AreaConstraint
	{
		TargetScaledArea = TargetValue,
		SpringSettings = Spring
	};

	private BallSocket BallSocket => new BallSocket
	{
		LocalOffsetA = OffsetAC,
		LocalOffsetB = OffsetB,
		SpringSettings = Spring
	};

	private BallSocketMotor BallSocketMotor => new BallSocketMotor
	{
		LocalOffsetB = OffsetB,
		TargetVelocityLocalA = TargetVector.XYZ(),
		Settings = Motor
	};

	private BallSocketServo BallSocketServo => new BallSocketServo
	{
		LocalOffsetA = OffsetAC,
		LocalOffsetB = OffsetB,
		SpringSettings = Spring,
		ServoSettings = Servo
	};

	private CenterDistanceConstraint CenterDistanceConstraint => new CenterDistanceConstraint
	{
		TargetDistance = TargetValue,
		SpringSettings = Spring
	};

	private CenterDistanceLimit CenterDistanceLimit => new CenterDistanceLimit
	{
		MinimumDistance = MinValue,
		MaximumDistance = MaxValue,
		SpringSettings = Spring
	};

	private DistanceLimit DistanceLimit => new DistanceLimit
	{
		LocalOffsetA = OffsetAC,
		LocalOffsetB = OffsetB,
		MinimumDistance = MinValue,
		MaximumDistance = MaxValue,
		SpringSettings = Spring
	};

	private DistanceServo DistanceServo => new DistanceServo
	{
		LocalOffsetA = OffsetAC,
		LocalOffsetB = OffsetB,
		TargetDistance = TargetValue,
		ServoSettings = Servo,
		SpringSettings = Spring
	};

	private Hinge Hinge => new Hinge
	{
		LocalHingeAxisA = AxisA,
		LocalHingeAxisB = AxisB,
		LocalOffsetA = OffsetAC,
		LocalOffsetB = OffsetB,
		SpringSettings = Spring
	};

	private LinearAxisBalance LinearAxisBalance => new LinearAxisBalance
	{
		LocalAxisA = AxisA,
		LocalOffsetB = OffsetB,
		LocalOffsetC = OffsetC,
		TargetFraction = TargetValue,
		ServoSettings = Servo,
		SpringSettings = Spring
	};

	private LinearAxisLookAt LinearAxisLookAt => new LinearAxisLookAt
	{
		LocalAxisA = AxisA,
		LocalOffsetB = OffsetB,
		LocalOffsetC = OffsetC,
		TargetOffset = TargetValue,
		ServoSettings = Servo,
		SpringSettings = Spring
	};

	private LinearAxisLimit LinearAxisLimit => new LinearAxisLimit
	{
		LocalAxis = AxisA,
		LocalOffsetA = OffsetAC,
		LocalOffsetB = OffsetB,
		MinimumOffset = MinValue,
		MaximumOffset = MaxValue,
		SpringSettings = Spring
	};

	private LinearAxisMotor LinearAxisMotor => new LinearAxisMotor
	{
		LocalAxis = AxisA,
		LocalOffsetA = OffsetAC,
		LocalOffsetB = OffsetB,
		TargetVelocity = TargetValue,
		Settings = Motor
	};

	private LinearAxisServo LinearAxisServo => new LinearAxisServo
	{
		LocalPlaneNormal = AxisA,
		LocalOffsetA = OffsetAC,
		LocalOffsetB = OffsetB,
		TargetOffset = TargetValue,
		SpringSettings = Spring,
		ServoSettings = Servo
	};

	private OneBodyAngularMotor OneBodyAngularMotor => new OneBodyAngularMotor
	{
		TargetVelocity = TargetVector.XYZ(),
		Settings = Motor
	};

	private OneBodyAngularServo OneBodyAngularServo => new OneBodyAngularServo
	{
		TargetOrientation = TargetVector.ToQuaternion(),
		SpringSettings = Spring,
		ServoSettings = Servo
	};

	private OneBodyLinearMotor OneBodyLinearMotor => new OneBodyLinearMotor
	{
		LocalOffset = OffsetAC,
		TargetVelocity = TargetVector.XYZ(),
		Settings = Motor
	};

	private OneBodyLinearServo OneBodyLinearServo => new OneBodyLinearServo
	{
		LocalOffset = OffsetAC,
		Target = TargetVector.XYZ(),
		SpringSettings = Spring,
		ServoSettings = Servo
	};

	private PointOnLineServo PointOnLineServo => new PointOnLineServo
	{
		LocalDirection = AxisA,
		LocalOffsetA = OffsetAC,
		LocalOffsetB = OffsetB,
		SpringSettings = Spring,
		ServoSettings = Servo
	};

	private SwingLimit SwingLimit => new SwingLimit
	{
		AxisLocalA = AxisA,
		AxisLocalB = AxisB,
		MinimumDot = MinValue,
		SpringSettings = Spring
	};

	private SwivelHinge SwivelHinge => new SwivelHinge
	{
		LocalSwivelAxisA = AxisA,
		LocalHingeAxisB = AxisB,
		LocalOffsetA = OffsetAC,
		LocalOffsetB = OffsetB,
		SpringSettings = Spring
	};

	private TwistLimit TwistLimit => new TwistLimit
	{
		LocalBasisA = BasisA,
		LocalBasisB = BasisB,
		MinimumAngle = MinValue,
		MaximumAngle = MaxValue,
		SpringSettings = Spring
	};

	private TwistMotor TwistMotor => new TwistMotor
	{
		LocalAxisA = AxisA,
		LocalAxisB = AxisB,
		TargetVelocity = TargetValue,
		Settings = Motor
	};

	private TwistServo TwistServo => new TwistServo
	{
		LocalBasisA = BasisA,
		LocalBasisB = BasisB,
		TargetAngle = TargetValue,
		SpringSettings = Spring,
		ServoSettings = Servo
	};

	private VolumeConstraint VolumeConstraint => new VolumeConstraint
	{
		TargetScaledVolume = TargetValue,
		SpringSettings = Spring
	};

	private Weld Weld => new Weld
	{
		LocalOffset = OffsetAC,
		LocalOrientation = BasisB,
		SpringSettings = Spring
	};

	private int AddOrUpdate(Simulation s, int bh, int ph, int ch, Collider pc, PhysicsObjectConfig[] children)
	{
		return Type switch
		{
			ConstraintType.AngularAxisGearMotor => AddOrUpdate2<AngularAxisGearMotor>(s, ch, bh, ph, pc, children, AngularAxisGearMotor), 
			ConstraintType.AngularAxisMotor => AddOrUpdate2<AngularAxisMotor>(s, ch, bh, ph, pc, children, AngularAxisMotor), 
			ConstraintType.AngularHinge => AddOrUpdate2<AngularHinge>(s, ch, bh, ph, pc, children, AngularHinge), 
			ConstraintType.AngularMotor => AddOrUpdate2<AngularMotor>(s, ch, bh, ph, pc, children, AngularMotor), 
			ConstraintType.AngularServo => AddOrUpdate2<AngularServo>(s, ch, bh, ph, pc, children, AngularServo), 
			ConstraintType.AngularSwivelHinge => AddOrUpdate2<AngularSwivelHinge>(s, ch, bh, ph, pc, children, AngularSwivelHinge), 
			ConstraintType.Area => AddOrUpdate3<AreaConstraint>(s, ch, bh, ph, pc, children, AreaConstraint), 
			ConstraintType.BallSocket => AddOrUpdate2<BallSocket>(s, ch, bh, ph, pc, children, BallSocket), 
			ConstraintType.BallSocketMotor => AddOrUpdate2<BallSocketMotor>(s, ch, bh, ph, pc, children, BallSocketMotor), 
			ConstraintType.BallSocketServo => AddOrUpdate2<BallSocketServo>(s, ch, bh, ph, pc, children, BallSocketServo), 
			ConstraintType.CenterDistance => AddOrUpdate2<CenterDistanceConstraint>(s, ch, bh, ph, pc, children, CenterDistanceConstraint), 
			ConstraintType.CenterDistanceLimit => AddOrUpdate2<CenterDistanceLimit>(s, ch, bh, ph, pc, children, CenterDistanceLimit), 
			ConstraintType.DistanceLimit => AddOrUpdate2<DistanceLimit>(s, ch, bh, ph, pc, children, DistanceLimit), 
			ConstraintType.DistanceServo => AddOrUpdate2<DistanceServo>(s, ch, bh, ph, pc, children, DistanceServo), 
			ConstraintType.Hinge => AddOrUpdate2<Hinge>(s, ch, bh, ph, pc, children, Hinge), 
			ConstraintType.LinearAxisBalance => AddOrUpdate3<LinearAxisBalance>(s, ch, bh, ph, pc, children, LinearAxisBalance), 
			ConstraintType.LinearAxisLookAt => AddOrUpdate3<LinearAxisLookAt>(s, ch, bh, ph, pc, children, LinearAxisLookAt), 
			ConstraintType.LinearAxisLimit => AddOrUpdate2<LinearAxisLimit>(s, ch, bh, ph, pc, children, LinearAxisLimit), 
			ConstraintType.LinearAxisMotor => AddOrUpdate2<LinearAxisMotor>(s, ch, bh, ph, pc, children, LinearAxisMotor), 
			ConstraintType.LinearAxisServo => AddOrUpdate2<LinearAxisServo>(s, ch, bh, ph, pc, children, LinearAxisServo), 
			ConstraintType.OneBodyAngularMotor => AddOrUpdate1<OneBodyAngularMotor>(s, ch, bh, OneBodyAngularMotor), 
			ConstraintType.OneBodyAngularServo => AddOrUpdate1<OneBodyAngularServo>(s, ch, bh, OneBodyAngularServo), 
			ConstraintType.OneBodyLinearMotor => AddOrUpdate1<OneBodyLinearMotor>(s, ch, bh, OneBodyLinearMotor), 
			ConstraintType.OneBodyLinearServo => AddOrUpdate1<OneBodyLinearServo>(s, ch, bh, OneBodyLinearServo), 
			ConstraintType.PointOnLineServo => AddOrUpdate2<PointOnLineServo>(s, ch, bh, ph, pc, children, PointOnLineServo), 
			ConstraintType.SwingLimit => AddOrUpdate2<SwingLimit>(s, ch, bh, ph, pc, children, SwingLimit), 
			ConstraintType.SwivelHinge => AddOrUpdate2<SwivelHinge>(s, ch, bh, ph, pc, children, SwivelHinge), 
			ConstraintType.TwistLimit => AddOrUpdate2<TwistLimit>(s, ch, bh, ph, pc, children, TwistLimit), 
			ConstraintType.TwistMotor => AddOrUpdate2<TwistMotor>(s, ch, bh, ph, pc, children, TwistMotor), 
			ConstraintType.TwistServo => AddOrUpdate2<TwistServo>(s, ch, bh, ph, pc, children, TwistServo), 
			ConstraintType.Volume => AddOrUpdate4<VolumeConstraint>(s, ch, bh, ph, pc, children, VolumeConstraint), 
			ConstraintType.Weld => AddOrUpdate2<Weld>(s, ch, bh, ph, pc, children, Weld), 
			_ => -1, 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private int AddOrUpdate1<TDesc>(Simulation s, int ch, int bh, in TDesc desc) where TDesc : unmanaged, IOneBodyConstraintDescription<TDesc>
	{
		if (TryUpdate(s, desc, ch))
		{
			return ch;
		}
		if (bh < 0)
		{
			return -1;
		}
		return s.Solver.Add(new BodyHandle(bh), in desc).Value;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private int AddOrUpdate2<TDesc>(Simulation s, int ch, int bh, int ph, Collider pc, PhysicsObjectConfig[] children, in TDesc desc) where TDesc : unmanaged, ITwoBodyConstraintDescription<TDesc>
	{
		if (TryUpdate(s, desc, ch))
		{
			return ch;
		}
		int num = (ParentIsB ? bh : ph);
		int num2 = (ParentIsB ? ph : bh);
		if (Targets != null && Targets.Length == 2)
		{
			if (pc == Targets[0])
			{
				num = bh;
			}
			if (pc == Targets[1])
			{
				num2 = bh;
			}
			if (children != null)
			{
				for (int i = 0; i < children.Length; i++)
				{
					Collider collider = children[i].Collider;
					if (collider == Targets[0])
					{
						num = children[i].Handle;
					}
					if (collider == Targets[1])
					{
						num2 = children[i].Handle;
					}
				}
			}
		}
		if (num < 0 || num2 < 0)
		{
			return -1;
		}
		return s.Solver.Add(new BodyHandle(num), new BodyHandle(num2), in desc).Value;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private int AddOrUpdate3<TDesc>(Simulation s, int ch, int bh, int ph, Collider pc, PhysicsObjectConfig[] children, in TDesc desc) where TDesc : unmanaged, IThreeBodyConstraintDescription<TDesc>
	{
		if (TryUpdate(s, desc, ch))
		{
			return ch;
		}
		if (Targets == null || Targets.Length != 3)
		{
			return -1;
		}
		int num = ((pc == Targets[0]) ? bh : (-1));
		int num2 = ((pc == Targets[1]) ? bh : (-1));
		int num3 = ((pc == Targets[2]) ? bh : (-1));
		if (children != null)
		{
			for (int i = 0; i < children.Length; i++)
			{
				Collider collider = children[i].Collider;
				if (collider == Targets[0])
				{
					num = children[i].Handle;
				}
				if (collider == Targets[1])
				{
					num2 = children[i].Handle;
				}
				if (collider == Targets[2])
				{
					num3 = children[i].Handle;
				}
			}
		}
		if (num < 0 || num2 < 0 || num3 < 0)
		{
			return -1;
		}
		return s.Solver.Add(new BodyHandle(num), new BodyHandle(num2), new BodyHandle(num3), in desc).Value;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private int AddOrUpdate4<TDesc>(Simulation s, int ch, int bh, int ph, Collider pc, PhysicsObjectConfig[] children, in TDesc desc) where TDesc : unmanaged, IFourBodyConstraintDescription<TDesc>
	{
		if (TryUpdate(s, desc, ch))
		{
			return ch;
		}
		if (Targets == null || Targets.Length != 4)
		{
			return -1;
		}
		int num = ((pc == Targets[0]) ? bh : (-1));
		int num2 = ((pc == Targets[1]) ? bh : (-1));
		int num3 = ((pc == Targets[2]) ? bh : (-1));
		int num4 = ((pc == Targets[3]) ? bh : (-1));
		for (int i = 0; i < children.Length; i++)
		{
			Collider collider = children[i].Collider;
			if (collider == Targets[0])
			{
				num = children[i].Handle;
			}
			if (collider == Targets[1])
			{
				num2 = children[i].Handle;
			}
			if (collider == Targets[2])
			{
				num3 = children[i].Handle;
			}
			if (collider == Targets[3])
			{
				num4 = children[i].Handle;
			}
		}
		if (num < 0 || num2 < 0 || num3 < 0 || num4 < 0)
		{
			return -1;
		}
		return s.Solver.Add(new BodyHandle(num), new BodyHandle(num2), new BodyHandle(num3), new BodyHandle(num4), in desc).Value;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static bool TryUpdate<TDesc>(Simulation s, TDesc desc, int handle) where TDesc : unmanaged, IConstraintDescription<TDesc>
	{
		if (handle < 0)
		{
			return false;
		}
		s.Solver.ApplyDescription(new ConstraintHandle(handle), in desc);
		return true;
	}

	public int AddToSimulation(Simulation s, in PhysicsObjectConfig config, int parentHandle, Collider parent)
	{
		if (parent != null)
		{
			CenterOfMassOffsetA = parent.CenterOfMassOffset;
		}
		return AddOrUpdate(s, config.Handle, parentHandle, -1, config.Collider, config.Children);
	}

	public void UpdateSimulation(Simulation s, int handle)
	{
		AddOrUpdate(s, -1, -1, handle, null, null);
	}

	public virtual void Read(MetaNodeReader reader)
	{
		Type = reader.ReadEnum("Type", ConstraintType.None);
		IsDynamic = reader.ReadBool("IsDynamic");
		AxisA = reader.ReadVector3("AxisA", default(Vector3));
		AxisB = reader.ReadVector3("AxisB", default(Vector3));
		AxisC = reader.ReadVector3("AxisC", default(Vector3));
		OffsetA = reader.ReadVector3("OffsetA", default(Vector3));
		OffsetB = reader.ReadVector3("OffsetB", default(Vector3));
		OffsetC = reader.ReadVector3("OffsetC", default(Vector3));
		BasisA = reader.ReadVector4("BasisA", default(Vector4)).ToQuaternion();
		BasisB = reader.ReadVector4("BasisB", default(Vector4)).ToQuaternion();
		MinValue = reader.ReadSingle("MinValue");
		MaxValue = reader.ReadSingle("MaxValue");
		TargetValue = reader.ReadSingle("TargetValue");
		TargetVector = reader.ReadVector4("TargetVector", default(Vector4));
		SpringFrequency = reader.ReadSingle("SpringFrequency", 30f);
		SpringDampingRatio = reader.ReadSingle("SpringDampingRatio", 1f);
		MotorMaximumForce = reader.ReadSingle("MotorMaximumForce");
		MotorDamping = reader.ReadSingle("MotorDamping", 1000000f);
		ServoBaseSpeed = reader.ReadSingle("ServoBaseSpeed");
		ServoMaximumSpeed = reader.ReadSingle("ServoMaximumSpeed", float.MaxValue);
		ServoMaximumForce = reader.ReadSingle("ServoMaximumForce", float.MaxValue);
	}

	public virtual void Write(MetaNodeWriter writer)
	{
		if (Type != ConstraintType.None)
		{
			writer.WriteEnum("Type", in Type);
		}
		if (IsDynamic)
		{
			writer.WriteBool("IsDynamic", IsDynamic);
		}
		if (AxisA != default(Vector3))
		{
			writer.WriteVector3("AxisA", in AxisA);
		}
		if (AxisB != default(Vector3))
		{
			writer.WriteVector3("AxisB", in AxisB);
		}
		if (AxisC != default(Vector3))
		{
			writer.WriteVector3("AxisC", in AxisC);
		}
		if (OffsetA != default(Vector3))
		{
			writer.WriteVector3("OffsetA", in OffsetA);
		}
		if (OffsetB != default(Vector3))
		{
			writer.WriteVector3("OffsetB", in OffsetB);
		}
		if (OffsetC != default(Vector3))
		{
			writer.WriteVector3("OffsetC", in OffsetC);
		}
		if (BasisA != default(Quaternion))
		{
			writer.WriteVector4("BasisA", BasisA.ToVector4());
		}
		if (BasisB != default(Quaternion))
		{
			writer.WriteVector4("BasisB", BasisB.ToVector4());
		}
		if (MinValue != 0f)
		{
			writer.WriteSingle("MinValue", MinValue);
		}
		if (MaxValue != 0f)
		{
			writer.WriteSingle("MaxValue", MaxValue);
		}
		if (TargetValue != 0f)
		{
			writer.WriteSingle("TargetValue", TargetValue);
		}
		if (TargetVector != default(Vector4))
		{
			writer.WriteVector4("TargetVector", in TargetVector);
		}
		if (SpringFrequency != 30f)
		{
			writer.WriteSingle("SpringFrequency", SpringFrequency);
		}
		if (SpringDampingRatio != 1f)
		{
			writer.WriteSingle("SpringDampingRatio", SpringDampingRatio);
		}
		if (MotorMaximumForce != 0f)
		{
			writer.WriteSingle("MotorMaximumForce", MotorMaximumForce);
		}
		if (MotorDamping != 1000000f)
		{
			writer.WriteSingle("MotorSoftness", MotorDamping);
		}
		if (ServoBaseSpeed != 0f)
		{
			writer.WriteSingle("ServoBaseSpeed", ServoBaseSpeed);
		}
		if (ServoMaximumSpeed != float.MaxValue)
		{
			writer.WriteSingle("ServoMaximumSpeed", ServoMaximumSpeed);
		}
		if (ServoMaximumForce != float.MaxValue)
		{
			writer.WriteSingle("ServoMaximumForce", ServoMaximumForce);
		}
	}
}
