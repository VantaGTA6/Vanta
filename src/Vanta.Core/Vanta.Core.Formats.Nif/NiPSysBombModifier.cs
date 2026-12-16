using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiPSysBombModifier : NiPSysModifier
{
	public NiPtr<NiNode> bombObject;

	public Vector3 bombAxis;

	public float decay;

	public float deltaV;

	public DecayType decayType;

	public SymmetryType symmetryType;

	public override void Read(NifReader r)
	{
		base.Read(r);
		bombObject = r.ReadPtr<NiNode>();
		bombAxis = r.ReadVector3();
		decay = r.ReadSingle();
		deltaV = r.ReadSingle();
		decayType = (DecayType)r.ReadUInt32();
		symmetryType = (SymmetryType)r.ReadUInt32();
	}
}
