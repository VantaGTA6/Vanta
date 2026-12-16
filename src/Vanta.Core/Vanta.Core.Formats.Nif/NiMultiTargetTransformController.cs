namespace Vanta.Core.Formats.Nif;

public class NiMultiTargetTransformController : NiInterpController
{
	public ushort numExtraTargets;

	public NiPtr<NiAVObject>[] extraTargets;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numExtraTargets = r.ReadUInt16();
		extraTargets = r.ReadPtrArr<NiAVObject>(numExtraTargets);
	}
}
