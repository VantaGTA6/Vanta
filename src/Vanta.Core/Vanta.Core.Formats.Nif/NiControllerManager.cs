namespace Vanta.Core.Formats.Nif;

public class NiControllerManager : NiTimeController
{
	public bool cumulative;

	public uint numControllerSequences;

	public NiPtr<NiControllerSequence>[] controllerSequences;

	public NiPtr<NiDefaultAVObjectPalette> objectPalette;

	public override void Read(NifReader r)
	{
		base.Read(r);
		cumulative = r.ReadBoolNi();
		numControllerSequences = r.ReadUInt32();
		controllerSequences = r.ReadPtrArr<NiControllerSequence>(numControllerSequences);
		objectPalette = r.ReadPtr<NiDefaultAVObjectPalette>();
	}
}
