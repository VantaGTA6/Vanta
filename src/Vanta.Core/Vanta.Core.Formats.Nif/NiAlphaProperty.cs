namespace Vanta.Core.Formats.Nif;

public class NiAlphaProperty : NiProperty
{
	public ushort flags;

	public byte threshold;

	public ushort unknownShort1;

	public uint unknownInt2;

	public override void Read(NifReader r)
	{
		base.Read(r);
		flags = r.ReadUInt16();
		threshold = r.ReadByte();
		if (r.Version <= NiFileVersion.V2_3)
		{
			unknownShort1 = r.ReadUInt16();
			unknownInt2 = r.ReadUInt32();
		}
	}
}
