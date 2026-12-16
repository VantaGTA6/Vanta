using System;
using System.Collections.Generic;
using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuUtilities;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.UI;
using Vanta.Core.Utilities;

namespace Vanta.Core.Physics.Vehicles;

public class Vehicle : Entity
{
	public Vector3 ViewDirection = Vector3.UnitY;

	public Vector3 RotationInput;

	public Vector3 MovementInput;

	public Vector2 MovementDirection;

	public bool Jump;

	public bool Boost;

	public bool HandBrake;

	public float Acceleration;

	public float Braking;

	public float SteeringSpeed = 3f;

	public float MaxSteeringAngle = 0.9424779f;

	public float SteeringCenterY;

	public float WheelBaseLength;

	public float AckermanSteeringAmount = 1f;

	public float ForwardSpeed = 100f;

	public float ForwardForce = 2000f;

	public float ReverseSpeed = 50f;

	public float ReverseForce = 1000f;

	public float IdleForce = 0.25f;

	public float BrakeForce = 2000f;

	public float BoostMultiplier = 2f;

	public float WheelFriction = 2.3f;

	public float WheelSpringDamping = 0.7f;

	public float WheelSpringFrequency = 30f;

	public float WheelMaxRecoveryVelocity = 2f;

	public float SuspensionSolidDamping = 3f;

	public float SuspensionSolidFrequency = 100f;

	public float SuspensionCompressDamping = 0.8f;

	public float SuspensionCompressFrequency = 5f;

	public float SuspensionReboundDamping = 1.2f;

	public float SuspensionReboundFrequency = 2.5f;

	public float SuspensionSwayBarDamping = 0.8f;

	public float SuspensionSwayBarFrequency = 0.6f;

	public float SuspensionSwayBarTarget = 1f;

	public Vector3 DriverSeatPosition = new Vector3(0.6f, 0f, 0.5f);

	public VehicleWheel[] Wheels;

	public float CurrentSteerAngle;

	public float CurrentDriveSpeed;

	public float CurrentDriveForce;

	public float CurrentBrakeForce;

	public bool CurrentSteerAngleChanged;

	public bool CurrentDriveSpeedChanged;

	public bool CurrentDriveForceChanged;

	public bool CurrentBrakeForceChanged;

	public Vehicle()
	{
		PhysicsType = PhysicsObjectType.Dynamic;
	}

	public void CreateTestCar()
	{
		Vector3[] array = new Vector3[4]
		{
			new Vector3(-0.9f, 1.7f, -0.25f),
			new Vector3(0.9f, 1.7f, -0.25f),
			new Vector3(-0.9f, -1.5f, -0.25f),
			new Vector3(0.9f, -1.5f, -0.25f)
		};
		Quaternion rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -(float)Math.PI / 2f);
		Quaternion rotation2 = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)Math.PI / 2f);
		Bone[] array2 = new Bone[5]
		{
			new Bone
			{
				Name = "Chassis"
			},
			new Bone
			{
				Name = "WheelFL",
				Position = array[0],
				Rotation = rotation
			},
			new Bone
			{
				Name = "WheelFR",
				Position = array[1],
				Rotation = rotation2
			},
			new Bone
			{
				Name = "WheelRL",
				Position = array[2],
				Rotation = rotation
			},
			new Bone
			{
				Name = "WheelRR",
				Position = array[3],
				Rotation = rotation2
			}
		};
		for (int i = 1; i < 5; i++)
		{
			Bone obj = array2[i];
			obj.Index = i;
			obj.Parent = array2[0];
			obj.ResetAnimTransform();
		}
		Skeleton skeleton = new Skeleton
		{
			Bones = array2,
			AnimateRenderables = true
		};
		skeleton.BuildBonesDictionary();
		skeleton.UpdateBoneTransforms();
		Shape shape = createWheelShape(1);
		Shape shape2 = createWheelShape(2);
		Shape shape3 = createWheelShape(3);
		Shape shape4 = createWheelShape(4);
		Shape shape5 = createHubShape(1);
		Shape shape6 = createHubShape(2);
		Shape shape7 = createHubShape(3);
		Shape shape8 = createHubShape(4);
		VehicleWheel vehicleWheel = new VehicleWheel(this, shape.Collider)
		{
			IsBrakeWheel = true,
			IsSteerWheel = true
		};
		VehicleWheel vehicleWheel2 = new VehicleWheel(this, shape2.Collider)
		{
			IsBrakeWheel = true,
			IsSteerWheel = true
		};
		VehicleWheel vehicleWheel3 = new VehicleWheel(this, shape3.Collider)
		{
			IsBrakeWheel = true,
			IsDriveWheel = true
		};
		VehicleWheel vehicleWheel4 = new VehicleWheel(this, shape4.Collider)
		{
			IsBrakeWheel = true,
			IsDriveWheel = true
		};
		Wheels = new VehicleWheel[4] { vehicleWheel, vehicleWheel2, vehicleWheel3, vehicleWheel4 };
		for (int j = 0; j < 4; j++)
		{
			VehicleWheel obj2 = Wheels[j];
			obj2.RestPosition = array[j];
			obj2.SuspensionLimitLower = -0.25f;
			obj2.SuspensionLimitUpper = 0.25f;
			obj2.CreateDriveMotor();
			obj2.CreateSimpleSuspension();
			obj2.InitColliderConstraints();
		}
		SteeringCenterY = -1.5f;
		WheelBaseLength = 3.2f;
		Shape shape9 = Shape.CreateBox(new Vector3(1.85f, 4.73f, 0.7f), uint.MaxValue, 0.1f);
		Texture attrs = Texture.CreateOnePx(new Colour(0.8f, 0.2f, 1f, 1f));
		Texture albedo = Texture.CreateOnePx(new Colour(0.4f, 0.4f, 0.4f, 1f));
		shape9.SetDefaultTextures(albedo, null, attrs);
		shape9.BoneIndex = 0;
		Collider collider = shape9.Collider;
		float num = (collider.Mass = 700f);
		collider.ComputeBasicBodyInertia(ColliderType.Box, new Vector3(1.8f, 4f, 0.2f));
		Symmetric3x3 b = default;
		Symmetric3x3.Invert(in collider.BodyInertia.InverseInertiaTensor, out var inverse);
		CompoundBuilder.GetOffsetInertiaContribution(new Vector3(0f, 0f, -0.5f), num, out var contribution);
		Symmetric3x3.Add(in contribution, in b, out b);
		Symmetric3x3.Add(in b, in inverse, out b);
		float num2 = 400f;
		BodyInertia bodyInertia = new Box(0.5f, 1f, 0.5f).ComputeInertia(num2);
		Symmetric3x3.Invert(in bodyInertia.InverseInertiaTensor, out var inverse2);
		CompoundBuilder.GetOffsetInertiaContribution(new Vector3(0f, 3.5f, -0.5f), num2, out var contribution2);
		Symmetric3x3.Add(in contribution2, in b, out b);
		Symmetric3x3.Add(in b, in inverse2, out b);
		Symmetric3x3.Invert(in b, out collider.BodyInertia.InverseInertiaTensor);
		collider.BodyInertia.InverseMass = 1f / (num + num2);
		EditablePart[] partChildren = new Collider[4] { vehicleWheel.Collider, vehicleWheel2.Collider, vehicleWheel3.Collider, vehicleWheel4.Collider };
		collider.PartChildren = partChildren;
		collider.BoneIndex = -1;
		Model model = CreateBadgeModel(new Vector3(0.6f, -2.39f, 0.25f));
		Model model2 = CreateNumberplate(new Vector3(0f, 2.37f, -0.28f));
		Model model3 = new Model(shape9, shape, shape2, shape3, shape4, shape5, shape6, shape7, shape8);
		Piece piece = new Piece("Test Car", model3, model, model2);
		piece.Skeleton = skeleton;
		piece.Collider = collider;
		piece.UpdateBounds();
		SetSkeleton(skeleton);
		Light light = CreateHeadLight(new Vector3(0.7f, 2.4f, 0f), new Vector3(0f, 1f, 0f));
		Light light2 = CreateHeadLight(new Vector3(-0.7f, 2.4f, 0f), new Vector3(0f, 1f, 0f));
		Light light3 = CreateNeonLight(new Vector3(0.8f, 0.1f, -0.37f), new Vector3(0f, 1f, 0f), 1f);
		Light light4 = CreateNeonLight(new Vector3(-0.8f, 0.1f, -0.37f), new Vector3(0f, 1f, 0f), 1f);
		Light light5 = CreateNeonLight(new Vector3(0f, 2.2f, -0.37f), new Vector3(1f, 0f, 0f), 0.7f);
		Light light6 = CreateNeonLight(new Vector3(0f, -2.2f, -0.37f), new Vector3(1f, 0f, 0f), 0.7f);
		SetLights(light, light2, light3, light4, light5, light6);
		EnableLights(enable: false);
		Name = piece.Name;
		SetPiece(piece);
		UpdateBounds();
		static Shape createHubShape(int boneIndex)
		{
			Shape shape10 = Shape.CreateBox(new Vector3(0.05f, 0.2f, 0.2f));
			Texture attrs2 = Texture.CreateOnePx(new Colour(0.8f, 0.9f, 1f, 1f));
			Texture albedo2 = null;
			shape10.SetDefaultTextures(albedo2, null, attrs2);
			shape10.BoneIndex = boneIndex;
			return shape10;
		}
		Shape createWheelShape(int boneIndex)
		{
			Shape shape10 = Shape.CreateCylinder(4, invert: false, 0.4f, 0.18f, recenter: true, uint.MaxValue, null, 0.25f);
			shape10.BoneIndex = boneIndex;
			Collider collider2 = shape10.Collider;
			collider2.BoneIndex = boneIndex;
			collider2.BodyFriction = WheelFriction;
			return shape10;
		}
	}

	public void CreateTestCar2()
	{
		float wheelradf = 0.4f;
		float wheelradr = 0.4f;
		float width = 0.2f;
		float width2 = 0.25f;
		float wheeldensity = 0.5f;
		float enginedensity = 0.6f;
		float bodydensity = 0.55f;
		float bodywidth = 1.7f;
		Texture attrs = Texture.CreateOnePx(new Colour(0.8f, 0.2f, 1f, 1f));
		Texture albedo = Texture.CreateOnePx(new Colour(0.4f, 0.4f, 0.4f, 1f));
		Texture tireparmtex = Texture.CreateOnePx(new Colour(0.1f, 0f, 1f, 1f));
		Texture tirecolourtex = Texture.CreateOnePx(new Colour(0.05f, 0.05f, 0.05f, 1f));
		Texture rimparmtex = Texture.CreateOnePx(new Colour(0.8f, 0.9f, 1f, 1f));
		Vector3 axlef = new Vector3(0.8f, 1.4f, -0.25f);
		Vector3 axler = new Vector3(0.8f, -1.5f, -0.25f);
		Vector3 vector = new Vector3(0.35f, 1.35f, -0.26f);
		Vector3 vector2 = new Vector3(0.4f, -0.8f, -0.2f);
		float susplimupper = 0.15f;
		float susplimlower = -0.25f;
		Vector3[] wheelpos = new Vector3[4]
		{
			new Vector3(0f - axlef.X, axlef.Y, axlef.Z),
			new Vector3(axlef.X, axlef.Y, axlef.Z),
			new Vector3(0f - axler.X, axler.Y, axler.Z),
			new Vector3(axler.X, axler.Y, axler.Z)
		};
		Vector3[] susppos = new Vector3[4]
		{
			new Vector3(0f - vector.X, vector.Y, vector.Z),
			new Vector3(vector.X, vector.Y, vector.Z),
			new Vector3(0f - vector2.X, vector2.Y, vector2.Z),
			new Vector3(vector2.X, vector2.Y, vector2.Z)
		};
		SteeringCenterY = axler.Y;
		WheelBaseLength = axlef.Y - axler.Y;
		Quaternion rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -(float)Math.PI / 2f);
		Quaternion rotation2 = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)Math.PI / 2f);
		Bone[] array = new Bone[9]
		{
			new Bone
			{
				Name = "Chassis"
			},
			new Bone
			{
				Name = "WheelFL",
				Position = wheelpos[0],
				Rotation = rotation
			},
			new Bone
			{
				Name = "WheelFR",
				Position = wheelpos[1],
				Rotation = rotation2
			},
			new Bone
			{
				Name = "WheelRL",
				Position = wheelpos[2],
				Rotation = rotation
			},
			new Bone
			{
				Name = "WheelRR",
				Position = wheelpos[3],
				Rotation = rotation2
			},
			new Bone
			{
				Name = "SuspensionFL",
				Position = susppos[0]
			},
			new Bone
			{
				Name = "SuspensionFR",
				Position = susppos[1]
			},
			new Bone
			{
				Name = "SuspensionRL",
				Position = susppos[2]
			},
			new Bone
			{
				Name = "SuspensionRR",
				Position = susppos[3]
			}
		};
		for (int i = 1; i < 9; i++)
		{
			Bone obj = array[i];
			obj.Index = i;
			obj.Parent = array[0];
			obj.ResetAnimTransform();
		}
		Skeleton skeleton = new Skeleton
		{
			Bones = array,
			AnimateRenderables = true
		};
		skeleton.BuildBonesDictionary();
		skeleton.UpdateBoneTransforms();
		Piece piece = createChassis();
		Model model = piece.AllModels[0];
		Collider chassisc = piece.Collider;
		Vanta.Core.Engine.Mesh[] meshes = model.Meshes;
		foreach (Vanta.Core.Engine.Mesh obj2 in meshes)
		{
			obj2.SetDefaultTextures(albedo, null, attrs);
			obj2.BoneIndex = 0;
		}
		VehicleWheel vehicleWheel = createWheel(0, 1, wheelradf, width, 1, steer: true, drive: false, null);
		VehicleWheel vehicleWheel2 = createWheel(1, 2, wheelradf, width, 1, steer: true, drive: false, vehicleWheel);
		VehicleWheel vehicleWheel3 = createWheel(2, 3, wheelradr, width2, 2, steer: false, drive: true, null);
		VehicleWheel vehicleWheel4 = createWheel(3, 4, wheelradr, width2, 2, steer: false, drive: true, vehicleWheel3);
		Model model2 = CreateWheelModel("WheelFL", 1, wheelradf, width, tirecolourtex, tireparmtex, rimparmtex);
		Model model3 = CreateWheelModel("WheelFR", 2, wheelradf, width, tirecolourtex, tireparmtex, rimparmtex);
		Model model4 = CreateWheelModel("WheelRL", 3, wheelradr, width2, tirecolourtex, tireparmtex, rimparmtex);
		Model model5 = CreateWheelModel("WheelRR", 4, wheelradr, width2, tirecolourtex, tireparmtex, rimparmtex);
		Wheels = new VehicleWheel[4] { vehicleWheel, vehicleWheel2, vehicleWheel3, vehicleWheel4 };
		chassisc.PartChildren = new EditablePart[4] { vehicleWheel.Collider, vehicleWheel2.Collider, vehicleWheel3.Collider, vehicleWheel4.Collider };
		List<Constraint> list = new List<Constraint>();
		GetSuspensionChassisConstraints(Wheels, list);
		list.Add(CreateSpinStabilizer());
		chassisc.Constraints = list.ToArray();
		Model model6 = CreateBadgeModel(new Vector3(0.1f, -2f, -0.02f));
		Model model7 = CreateNumberplate(new Vector3(0f, 1.8f, -0.28f));
		Piece piece2 = new Piece("Test Car", model, model2, model3, model4, model5, model6, model7);
		piece2.Skeleton = skeleton;
		piece2.Collider = chassisc;
		piece2.UpdateBounds();
		SetSkeleton(skeleton);
		Light light = CreateHeadLight(new Vector3(0.7f, 2.4f, 0f), new Vector3(0f, 1f, 0f));
		Light light2 = CreateHeadLight(new Vector3(-0.7f, 2.4f, 0f), new Vector3(0f, 1f, 0f));
		Light light3 = CreateNeonLight(new Vector3(0.8f, 0.1f, -0.37f), new Vector3(0f, 1f, 0f), 1f);
		Light light4 = CreateNeonLight(new Vector3(-0.8f, 0.1f, -0.37f), new Vector3(0f, 1f, 0f), 1f);
		Light light5 = CreateNeonLight(new Vector3(0f, 2.2f, -0.37f), new Vector3(1f, 0f, 0f), 0.7f);
		Light light6 = CreateNeonLight(new Vector3(0f, -2.2f, -0.37f), new Vector3(1f, 0f, 0f), 0.7f);
		SetLights(light, light2, light3, light4, light5, light6);
		EnableLights(enable: false);
		Name = piece2.Name;
		SetPiece(piece2);
		UpdateBounds();
		Piece createChassis()
		{
			float z = 0.4f;
			float x = bodywidth;
			float num = axlef.Y - axler.Y - wheelradf - wheelradr - 0.2f;
			float num2 = (axlef.Y + axler.Y) * 0.5f;
			float z2 = -0.2f;
			Matrix3x4 matrix3x = Matrix3x4.CreateTranslation(new Vector3(0f, num2, z2));
			Shape shape = Shape.CreateBox(new Vector3(x, num, z), uint.MaxValue, bodydensity);
			float x2 = bodywidth * 0.5f;
			float num3 = wheelradf * 2.2f;
			float y = num2 + (num + num3) * 0.5f;
			Matrix3x4 matrix3x2 = Matrix3x4.CreateTranslation(new Vector3(0f, y, z2));
			Shape shape2 = Shape.CreateBox(new Vector3(x2, num3, z), uint.MaxValue, bodydensity);
			float x3 = bodywidth * 0.4f;
			float num4 = wheelradr * 2.45f;
			float y2 = num2 - (num + num4) * 0.5f;
			Matrix3x4 matrix3x3 = Matrix3x4.CreateTranslation(new Vector3(0f, y2, z2));
			Shape shape3 = Shape.CreateBox(new Vector3(x3, num4, z), uint.MaxValue, bodydensity);
			Shape shape4 = Shape.CreateBox(new Vector3(0.5f, 0.7f, 0.25f), uint.MaxValue, enginedensity);
			Matrix3x4 matrix3x4 = Matrix3x4.CreateTranslation(new Vector3(0f, y, -0.1f));
			return Piece.CreateCompound("Test Car Chassis", new Shape[4] { shape, shape2, shape3, shape4 }, new Matrix3x4[4] { matrix3x, matrix3x2, matrix3x3, matrix3x4 });
		}
		VehicleWheel createWheel(int wheeli, int bonei, float radius, float num, int type, bool steer, bool drive, VehicleWheel other)
		{
			bool flag = wheelpos[wheeli].X > 0f;
			float mass = (float)Math.PI * radius * radius * num * wheeldensity * 1000f;
			VehicleWheel vehicleWheel5 = CreateWheel(bonei, radius, num, mass);
			vehicleWheel5.IsBrakeWheel = true;
			vehicleWheel5.IsSteerWheel = steer;
			vehicleWheel5.IsDriveWheel = drive;
			vehicleWheel5.RestPosition = wheelpos[wheeli];
			vehicleWheel5.SuspensionPivot = susppos[wheeli];
			vehicleWheel5.SuspensionLimitLower = susplimlower;
			vehicleWheel5.SuspensionLimitUpper = susplimupper;
			vehicleWheel5.CreateDriveMotor(flag);
			switch (type)
			{
			case 0:
				vehicleWheel5.CreateSimpleSuspension();
				if (flag)
				{
					vehicleWheel5.SteerHinge.AxisB = -vehicleWheel5.SteerHinge.AxisB;
				}
				break;
			case 1:
				vehicleWheel5.CreateWishboneSuspension(chassisc, other);
				break;
			case 2:
				vehicleWheel5.CreateFixedAxleSuspension(chassisc, other);
				break;
			}
			vehicleWheel5.InitColliderConstraints();
			return vehicleWheel5;
		}
	}

	public void CalculateSteeringCenter()
	{
		if (Wheels == null)
		{
			return;
		}
		float num = 0f;
		int num2 = 0;
		float num3 = 0f;
		int num4 = 0;
		VehicleWheel[] wheels = Wheels;
		foreach (VehicleWheel vehicleWheel in wheels)
		{
			if (vehicleWheel != null)
			{
				if (vehicleWheel.IsSteerWheel)
				{
					num3 += vehicleWheel.RestPosition.Y;
					num4++;
				}
				else
				{
					num += vehicleWheel.RestPosition.Y;
					num2++;
				}
			}
		}
		num = ((num2 > 0) ? (num / (float)num2) : num);
		num3 = ((num4 > 0) ? (num3 / (float)num4) : num3);
		SteeringCenterY = num;
		WheelBaseLength = num3 - num;
	}

	public void InitChassisConstraints(Collider chassis, bool createSpinStabilizer)
	{
		if (chassis != null)
		{
			List<Constraint> list = new List<Constraint>();
			if (chassis.Constraints != null)
			{
				list.AddRange(chassis.Constraints);
			}
			GetSuspensionChassisConstraints(Wheels, list);
			if (createSpinStabilizer)
			{
				list.Add(CreateSpinStabilizer());
			}
			chassis.Constraints = list.ToArray();
		}
	}

	protected void GetSuspensionChassisConstraints(IEnumerable<VehicleWheel> wheels, List<Constraint> chascons)
	{
		foreach (VehicleWheel wheel in wheels)
		{
			if (wheel.SuspensionExtra != null)
			{
				chascons.AddRange(wheel.SuspensionExtra);
			}
		}
	}

	protected Constraint CreateSpinStabilizer(float damping = 0.95f)
	{
		return new Constraint
		{
			Type = ConstraintType.OneBodyAngularMotor,
			MotorDamping = damping,
			MotorMaximumForce = float.MaxValue
		};
	}

	protected VehicleWheel CreateWheel(int bonei, float radius, float width, float mass)
	{
		Collider collider = CreateWheelCollider(bonei, radius, width, mass);
		return new VehicleWheel(this, collider);
	}

	protected Collider CreateWheelCollider(int bonei, float radius, float width, float mass)
	{
		Collider collider = new Collider(ColliderType.Cylinder);
		collider.BoneIndex = bonei;
		collider.BodyFriction = WheelFriction;
		collider.BodySpringFrequency = WheelSpringFrequency;
		collider.BodySpringDampingRatio = WheelSpringDamping;
		collider.BodyMaxRecoveryVelocity = WheelMaxRecoveryVelocity;
		collider.PartSize = new Vector3(radius, width, 0f);
		collider.Mass = mass;
		collider.ComputeBodyInertia();
		return collider;
	}

	protected Model CreateWheelModel(string name, int bonei, float radius, float width, Texture tirecolourtex, Texture tireparmtex, Texture rimparmtex)
	{
		float num = radius * 0.1f;
		float num2 = radius - num;
		Shape shape = Shape.CreatePipe(16, endcaps: true, outside: true, inside: true, radius, num2, width);
		shape.Name = "Tyre";
		shape.SetDefaultTextures(tirecolourtex, null, tireparmtex);
		shape.BoneIndex = bonei;
		float num3 = radius * 0.1f;
		float num4 = num2 - num3;
		float height = width * 0.95f;
		Shape shape2 = Shape.CreatePipe(16, endcaps: true, outside: false, inside: true, num2, num4, height);
		Shape shape3 = Shape.CreateCylinder(8, invert: false, 0.11f, width * 0.5f);
		int num5 = 12;
		Vector3 size = new Vector3(num4 * 0.8f, width * 0.4f, 0.05f);
		Vector3 b = new Vector3(num4 - size.X * 0.5f, (width - size.Y) * -0.4f, 0f);
		Shape[] array = new Shape[num5 + 2];
		array[num5] = shape2;
		array[num5 + 1] = shape3;
		for (int i = 0; i < num5; i++)
		{
			float angle = (float)i / (float)num5 * ((float)Math.PI * 2f);
			Quaternion o = Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle);
			Matrix3x4 value = Matrix3x4.CreateTransform(o.Multiply(in b), in o);
			array[i] = Shape.CreateBox(size, uint.MaxValue, 0f, value);
		}
		Shape shape4 = Shape.Combine(array);
		shape4.Name = "Rim";
		shape4.SetDefaultShader();
		shape4.SetDefaultTextures(null, null, rimparmtex);
		shape4.UpdateBounds();
		shape4.BoneIndex = bonei;
		return new Model(shape, shape4)
		{
			Name = name
		};
	}

	protected Model CreateBadgeModel(Vector3 pos)
	{
		Vector3 p = pos;
		Vector3 p2 = pos - new Vector3(0f, 0f, 0.08f);
		Quaternion o = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)Math.PI / 2f);
		Matrix3x4 value = Matrix3x4.CreateTransform(in p, in o);
		Matrix3x4 value2 = Matrix3x4.CreateTransform(in p2, in o);
		Vanta.Core.Engine.Mesh text3D = UIFont.LargeFont.GetText3D("Vanta", Colour.White, 0.9f, null, value, 0.2f);
		Vanta.Core.Engine.Mesh text3D2 = UIFont.LargeFont.GetText3D("by zking0d", Colour.White, 0.9f, null, value2, 0.1f);
		Model result = new Model(text3D, text3D2)
		{
			Name = "Badge",
			RenderInShadowView = false
		};
		text3D.ShaderInputs.SetFloat4(3077061428u, new Vector4(1f, 1f, 1f, 0f));
		text3D2.ShaderInputs.SetFloat4(3077061428u, new Vector4(1f, 1f, 1f, 0f));
		return result;
	}

	protected Model CreateNumberplate(Vector3 pos)
	{
		Matrix3x4 value = Matrix3x4.CreateTranslation(in pos);
		Shape shape = Shape.CreateBox(new Vector3(0.45f, 0.01f, 0.13f), uint.MaxValue, 0f, value);
		Quaternion o = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)Math.PI) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)Math.PI / 2f);
		Vector3 vector = new Vector3(0.3f, 0.01f, 0.08f);
		Matrix3x4 value2 = Matrix3x4.CreateTransform(pos + vector, in o);
		string text = "VANTA";
		Vanta.Core.Engine.Mesh text3D = UIFont.LargeFont.GetText3D(text, Colour.Black, 0f, new Vector2(200f), value2, 0.3f, new Vector2(0.3f, 0.5f));
		Model result = new Model(shape, text3D)
		{
			Name = "Plate"
		};
		text3D.DontCastShadows = true;
		return result;
	}

	protected Light CreateHeadLight(Vector3 pos, Vector3 dir)
	{
		Vector3 perpVecNorm = dir.GetPerpVecNorm();
		Vector3 tx = Vector3.Normalize(Vector3.Cross(dir, perpVecNorm));
		Vector3 colour = new Vector3(1f, 1f, 1f);
		float range = 10f;
		float power = 5f;
		float intensity = 1f;
		float innerAngle = 0.3f;
		float outerAngle = 1f;
		Light light = Light.CreateSpot(pos, dir, tx, perpVecNorm, colour, intensity, range, power, innerAngle, outerAngle);
		light.Params.BoneIndex = 0;
		light.Params.UseBone = true;
		light.Entity = this;
		light.Name = "Headlight" + ((pos.X < 0f) ? "L" : "R");
		return light;
	}

	protected Light CreateNeonLight(Vector3 pos, Vector3 dir, float length)
	{
		Vector3 ext = new Vector3(0f, length, 0f);
		Vector3 perpVecNorm = dir.GetPerpVecNorm();
		Vector3 tx = Vector3.Normalize(Vector3.Cross(dir, perpVecNorm));
		Vector3 colour = new Vector3(0f, 0.6f, 0f);
		float range = 0.4f;
		float power = 5f;
		float intensity = 1f;
		Light light = Light.CreateCapsule(pos, ext, dir, tx, perpVecNorm, colour, intensity, range, power);
		light.Params.BoneIndex = 0;
		light.Params.UseBone = true;
		light.Name = "Neon";
		return light;
	}

	public void UpdateInputs(float elapsed)
	{
		if (Skeleton == null)
		{
			return;
		}
		MovementDirection = MovementInput.XY();
		float value = MovementDirection.X - CurrentSteerAngle;
		float num = SteeringSpeed * elapsed;
		float num2 = Math.Clamp(value, 0f - num, num);
		float currentSteerAngle = CurrentSteerAngle;
		CurrentSteerAngle = Math.Clamp(CurrentSteerAngle + num2, 0f - MaxSteeringAngle, MaxSteeringAngle);
		CurrentSteerAngleChanged = CurrentSteerAngle != currentSteerAngle;
		float num3 = 0f;
		float num4 = IdleForce;
		float num5 = Math.Clamp(Braking + (float)(HandBrake ? 1 : 0), 0f, 1.01f);
		float num6 = IdleForce + num5 * BrakeForce;
		float num7 = (Boost ? BoostMultiplier : 1f);
		if (Acceleration > 0f)
		{
			num4 = ForwardForce;
			num3 = Acceleration * ForwardSpeed * num7;
		}
		else if (MovementDirection.Y < 0f)
		{
			if (OrientationInv.Multiply(in Velocity).Y <= 0.1f)
			{
				num4 = ReverseForce;
				num3 = MovementDirection.Y * ReverseSpeed * num7;
				num6 = 0f;
			}
			else
			{
				num4 = num6;
				num3 = 0f;
			}
		}
		CurrentDriveSpeedChanged = CurrentDriveSpeed != num3;
		CurrentDriveForceChanged = CurrentDriveForce != num4;
		CurrentBrakeForceChanged = CurrentBrakeForce != num6;
		CurrentDriveSpeed = num3;
		CurrentDriveForce = num4;
		CurrentBrakeForce = num6;
		if (Wheels != null)
		{
			for (int i = 0; i < Wheels.Length; i++)
			{
				Wheels[i].Update();
			}
		}
	}
}
