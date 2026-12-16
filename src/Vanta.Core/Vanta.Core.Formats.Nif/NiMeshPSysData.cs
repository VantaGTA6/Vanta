namespace Vanta.Core.Formats.Nif;

public class NiMeshPSysData : NiPSysData
{
	public uint unknownInt2;

	public byte unknownByte3;

	public uint numUnknownInts1;

	public uint[] unknownInts1;

	public NiPtr<NiNode> unknownNode;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V10_2_0_0)
		{
			unknownInt2 = r.ReadUInt32();
			unknownByte3 = r.ReadByte();
			numUnknownInts1 = r.ReadUInt32();
			unknownInts1 = r.ReadUints(numUnknownInts1);
		}
		unknownNode = r.ReadPtr<NiNode>();
	}
}
