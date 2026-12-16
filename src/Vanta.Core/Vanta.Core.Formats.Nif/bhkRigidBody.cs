using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkRigidBody : bhkEntity
{
	public hkResponseType collisionResponse_;

	public byte unknownByte;

	public ushort processContactCallbackDelay_;

	public ushort[] unknown2Shorts;

	public OblivionLayer layerCopy;

	public byte colFilterCopy;

	public SkyrimLayer skyrimLayerCopy;

	public byte flagsAndPartNumberCopy;

	public ushort[] unknown7Shorts;

	public Vector4 translation;

	public Quaternion rotation;

	public Vector4 linearVelocity;

	public Vector4 angularVelocity;

	public Matrix3x4 inertia;

	public Vector4 center;

	public float mass;

	public float linearDamping;

	public float angularDamping;

	public float unknownTimefactorOrGravityfactor1;

	public float unknownTimefactorOrGravityfactor2;

	public float friction;

	public float rollingfrictionmultiplier_;

	public float restitution;

	public float maxLinearVelocity;

	public float maxAngularVelocity;

	public float penetrationDepth;

	public MotionSystem motionSystem;

	public DeactivatorType deactivatorType;

	public SolverDeactivation solverDeactivation;

	public MotionQuality qualityType;

	public uint unknownInt6;

	public uint unknownInt7;

	public uint unknownInt8;

	public uint unknownInt81;

	public uint numConstraints;

	public NiPtr<bhkSerializable>[] constraints;

	public uint unknownInt9;

	public ushort unknownInt91;

	public override void Read(NifReader r)
	{
		base.Read(r);
		collisionResponse_ = (hkResponseType)r.ReadByte();
		unknownByte = r.ReadByte();
		processContactCallbackDelay_ = r.ReadUInt16();
		unknown2Shorts = r.ReadUshorts(2u);
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			if (r.UserVersion >= 12)
			{
				skyrimLayerCopy = (SkyrimLayer)r.ReadByte();
				flagsAndPartNumberCopy = r.ReadByte();
			}
			else
			{
				layerCopy = (OblivionLayer)r.ReadByte();
				colFilterCopy = r.ReadByte();
			}
			unknown7Shorts = r.ReadUshorts(7u);
		}
		translation = r.ReadVector4();
		rotation = r.ReadVector4().ToQuaternion();
		linearVelocity = r.ReadVector4();
		angularVelocity = r.ReadVector4();
		inertia = r.ReadMatrix3x4();
		center = r.ReadVector4();
		mass = r.ReadSingle();
		linearDamping = r.ReadSingle();
		angularDamping = r.ReadSingle();
		if (r.UserVersion >= 12)
		{
			unknownTimefactorOrGravityfactor1 = r.ReadSingle();
			unknownTimefactorOrGravityfactor2 = r.ReadSingle();
		}
		friction = r.ReadSingle();
		if (r.UserVersion >= 12)
		{
			rollingfrictionmultiplier_ = r.ReadSingle();
		}
		restitution = r.ReadSingle();
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			maxLinearVelocity = r.ReadSingle();
			maxAngularVelocity = r.ReadSingle();
			penetrationDepth = r.ReadSingle();
		}
		motionSystem = (MotionSystem)r.ReadByte();
		deactivatorType = (DeactivatorType)r.ReadByte();
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			solverDeactivation = (SolverDeactivation)r.ReadByte();
			qualityType = (MotionQuality)r.ReadByte();
			unknownInt6 = r.ReadUInt32();
			unknownInt7 = r.ReadUInt32();
			unknownInt8 = r.ReadUInt32();
			if (r.UserVersion >= 12)
			{
				unknownInt81 = r.ReadUInt32();
			}
			numConstraints = r.ReadUInt32();
			constraints = r.ReadPtrArr<bhkSerializable>(numConstraints);
			if (r.UserVersion2 < 76)
			{
				unknownInt9 = r.ReadUInt32();
			}
			else
			{
				unknownInt91 = r.ReadUInt16();
			}
		}
		else
		{
			unknown7Shorts = r.ReadUshorts(7u);
			unknownInt6 = r.ReadUInt32();
			_ = r.Version;
			_ = 167772418;
			_ = r.UserVersion2;
			_ = 76;
		}
	}
}
