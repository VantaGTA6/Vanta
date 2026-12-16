using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiPSysRotationModifier : NiPSysModifier
{
	public float initialRotationSpeed;

	public float initialRotationSpeedVariation;

	public float initialRotationAngle;

	public float initialRotationAngleVariation;

	public bool randomRotSpeedSign;

	public bool randomInitialAxis;

	public Vector3 initialAxis;

	public Vector4 unknownVector;

	public byte unknownByte;

	public override void Read(NifReader r)
	{
		base.Read(r);
		initialRotationSpeed = r.ReadSingle();
		if (r.Version >= NiFileVersion.V20_0_0_4)
		{
			initialRotationSpeedVariation = r.ReadSingle();
			if (r.UserVersion2 == 155)
			{
				unknownVector = r.ReadVector4();
				unknownByte = r.ReadByte();
			}
			initialRotationAngle = r.ReadSingle();
			initialRotationAngleVariation = r.ReadSingle();
			randomRotSpeedSign = r.ReadBoolNi();
		}
		randomInitialAxis = r.ReadBoolNi();
		initialAxis = r.ReadVector3();
	}
}
