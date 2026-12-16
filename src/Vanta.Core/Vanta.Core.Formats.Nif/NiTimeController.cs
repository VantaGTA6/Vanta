namespace Vanta.Core.Formats.Nif;

public class NiTimeController : NiObject
{
	public NiPtr<NiTimeController> nextController;

	public ushort flags;

	public float frequency;

	public float phase;

	public float startTime;

	public float stopTime;

	public NiPtr<NiObjectNET> target;

	public uint unknownInteger;

	public override void Read(NifReader r)
	{
		base.Read(r);
		nextController = r.ReadPtr<NiTimeController>();
		flags = r.ReadUInt16();
		frequency = r.ReadSingle();
		phase = r.ReadSingle();
		startTime = r.ReadSingle();
		stopTime = r.ReadSingle();
		if (r.Version >= NiFileVersion.V3_3_0_13)
		{
			target = r.ReadPtr<NiObjectNET>();
		}
		if (r.Version <= NiFileVersion.V3_1)
		{
			unknownInteger = r.ReadUInt32();
		}
	}
}
