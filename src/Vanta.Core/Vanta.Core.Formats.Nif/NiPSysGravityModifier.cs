using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiPSysGravityModifier : NiPSysModifier
{
	public NiPtr<NiNode> gravityObject;

	public Vector3 gravityAxis;

	public float decay;

	public float strength;

	public ForceType forceType;

	public float turbulence;

	public float turbulenceScale;

	public byte unknownByte;

	public override void Read(NifReader r)
	{
		base.Read(r);
		gravityObject = r.ReadPtr<NiNode>();
		gravityAxis = r.ReadVector3();
		decay = r.ReadSingle();
		strength = r.ReadSingle();
		forceType = (ForceType)r.ReadUInt32();
		turbulence = r.ReadSingle();
		turbulenceScale = r.ReadSingle();
		if (r.Version >= NiFileVersion.V20_2_0_7 && r.UserVersion >= 11)
		{
			unknownByte = r.ReadByte();
		}
	}
}
