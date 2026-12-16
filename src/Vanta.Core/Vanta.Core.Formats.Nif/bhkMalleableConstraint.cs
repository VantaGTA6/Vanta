namespace Vanta.Core.Formats.Nif;

public class bhkMalleableConstraint : bhkConstraint
{
	public uint type;

	public uint unknownInt2;

	public NiPtr<NiObject> unknownLink1;

	public NiPtr<NiObject> unknownLink2;

	public uint unknownInt3;

	public HingeDescriptor hinge;

	public RagdollDescriptor ragdoll;

	public LimitedHingeDescriptor limitedHinge;

	public float tau;

	public float damping;

	public override void Read(NifReader r)
	{
		base.Read(r);
		type = r.ReadUInt32();
		unknownInt2 = r.ReadUInt32();
		unknownLink1 = r.ReadPtr<NiObject>();
		unknownLink2 = r.ReadPtr<NiObject>();
		unknownInt3 = r.ReadUInt32();
		if (type == 1)
		{
			hinge = r.ReadNif<HingeDescriptor>();
		}
		if (type == 7)
		{
			ragdoll = r.ReadNif<RagdollDescriptor>();
		}
		if (type == 2)
		{
			limitedHinge = r.ReadNif<LimitedHingeDescriptor>();
		}
		if (r.Version <= NiFileVersion.V20_0_0_5)
		{
			tau = r.ReadSingle();
		}
		damping = r.ReadSingle();
	}
}
