using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class RagdollDescriptor : INifReadable
{
	public Vector4 pivotA;

	public Vector4 planeA;

	public Vector4 twistA;

	public Vector4 pivotB;

	public Vector4 planeB;

	public Vector4 twistB;

	public Vector4 motorA;

	public Vector4 motorB;

	public float coneMaxAngle;

	public float planeMinAngle;

	public float planeMaxAngle;

	public float twistMinAngle;

	public float twistMaxAngle;

	public float maxFriction;

	public bool enableMotor;

	public MotorDescriptor motor;

	public void Read(NifReader r)
	{
		if (r.Version <= NiFileVersion.V20_0_0_5)
		{
			pivotA = r.ReadVector4();
			planeA = r.ReadVector4();
			twistA = r.ReadVector4();
			pivotB = r.ReadVector4();
			planeB = r.ReadVector4();
			twistB = r.ReadVector4();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7)
		{
			twistA = r.ReadVector4();
			planeA = r.ReadVector4();
			motorA = r.ReadVector4();
			pivotA = r.ReadVector4();
			twistB = r.ReadVector4();
			planeB = r.ReadVector4();
			motorB = r.ReadVector4();
			pivotB = r.ReadVector4();
		}
		coneMaxAngle = r.ReadSingle();
		planeMinAngle = r.ReadSingle();
		planeMaxAngle = r.ReadSingle();
		twistMinAngle = r.ReadSingle();
		twistMaxAngle = r.ReadSingle();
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
