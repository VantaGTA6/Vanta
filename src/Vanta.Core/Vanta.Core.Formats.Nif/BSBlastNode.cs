namespace Vanta.Core.Formats.Nif;

public class BSBlastNode : NiNode
{
	public byte unknownByte1;

	public short unknownShort2;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknownByte1 = r.ReadByte();
		unknownShort2 = r.ReadInt16();
	}
}
