using System.Numerics;
using Vanta.Core.Physics.Vehicles;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class EntityVehicleWheelDef : MetaNode
{
	public VehicleSuspensionType Suspension;

	public bool BrakeWheel;

	public bool DriveWheel;

	public bool SteerWheel;

	public string PairWheel;

	public float SuspensionLimitUpper;

	public float SuspensionLimitLower;

	public float SuspensionStrengthMult;

	public float SuspensionSwayBarMult;

	public float DriveForceMult;

	public float BrakeForceMult;

	public float HandbrakeForceMult;

	public Vector3 RestPosition;

	public Vector3 SuspensionPivot;

	public void Read(MetaNodeReader reader)
	{
		Suspension = reader.ReadEnum("@Suspension", VehicleSuspensionType.Simple);
		BrakeWheel = reader.ReadBool("@BrakeWheel");
		DriveWheel = reader.ReadBool("@DriveWheel");
		SteerWheel = reader.ReadBool("@SteerWheel");
		PairWheel = reader.ReadString("@PairWheel");
		SuspensionLimitUpper = reader.ReadSingle("SuspensionLimitUpper");
		SuspensionLimitLower = reader.ReadSingle("SuspensionLimitLower");
		SuspensionStrengthMult = reader.ReadSingle("SuspensionStrengthMult", 1f);
		SuspensionSwayBarMult = reader.ReadSingle("SuspensionSwayBarMult", 1f);
		DriveForceMult = reader.ReadSingle("DriveForceMult", 1f);
		BrakeForceMult = reader.ReadSingle("BrakeForceMult", 1f);
		HandbrakeForceMult = reader.ReadSingle("HandbrakeForceMult", 1f);
		RestPosition = reader.ReadVector3("RestPosition", default(Vector3));
		SuspensionPivot = reader.ReadVector3("SuspensionPivot", default(Vector3));
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteEnum("@Suspension", in Suspension);
		writer.WriteBool("@BrakeWheel", BrakeWheel);
		writer.WriteBool("@DriveWheel", DriveWheel);
		writer.WriteBool("@SteerWheel", SteerWheel);
		writer.WriteString("@PairWheel", PairWheel);
		writer.WriteSingle("SuspensionLimitUpper", SuspensionLimitUpper);
		writer.WriteSingle("SuspensionLimitLower", SuspensionLimitLower);
		writer.WriteSingle("SuspensionStrengthMult", SuspensionStrengthMult);
		writer.WriteSingle("SuspensionSwayBarMult", SuspensionSwayBarMult);
		writer.WriteSingle("DriveForceMult", DriveForceMult);
		writer.WriteSingle("BrakeForceMult", BrakeForceMult);
		writer.WriteSingle("HandbrakeForceMult", HandbrakeForceMult);
		writer.WriteVector3("RestPosition", in RestPosition);
		writer.WriteVector3("SuspensionPivot", in SuspensionPivot);
	}
}
