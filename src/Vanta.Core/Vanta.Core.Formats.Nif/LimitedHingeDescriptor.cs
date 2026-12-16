using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class LimitedHingeDescriptor : INifReadable
{
	public Vector4 pivotA;

	public Vector4 axleA;

	public Vector4 perp2AxleInA1;

	public Vector4 perp2AxleInA2;

	public Vector4 pivotB;

	public Vector4 axleB;

	public Vector4 perp2AxleInB2;

	public Vector4 perp2AxleInB1;

	public float minAngle;

	public float maxAngle;

	public float maxFriction;

	public bool enableMotor;

	public MotorDescriptor motor;

	public void Read(NifReader r)
	{
		if (r.Version <= NiFileVersion.V20_0_0_5)
		{
			pivotA = r.ReadVector4();
			axleA = r.ReadVector4();
			perp2AxleInA1 = r.ReadVector4();
			perp2AxleInA2 = r.ReadVector4();
			pivotB = r.ReadVector4();
			axleB = r.ReadVector4();
			perp2AxleInB2 = r.ReadVector4();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7)
		{
			axleA = r.ReadVector4();
			perp2AxleInA1 = r.ReadVector4();
			perp2AxleInA2 = r.ReadVector4();
			pivotA = r.ReadVector4();
			axleB = r.ReadVector4();
			perp2AxleInB1 = r.ReadVector4();
			perp2AxleInB2 = r.ReadVector4();
			pivotB = r.ReadVector4();
		}
		minAngle = r.ReadSingle();
		maxAngle = r.ReadSingle();
		maxFriction = r.ReadSingle();
		if (r.Version >= NiFileVersion.V20_2_0_7)
		{
			enableMotor = r.ReadBoolNi();
			if (enableMotor)
			{
				motor = r.ReadNif<MotorDescriptor>();
			}
		}
	}
}
