namespace Vanta.Core.Formats.Nif;

public class BSValueNode : NiNode
{
	public int value;

	public byte unknownByte2;

	public override void Read(NifReader r)
	{
		base.Read(r);
		value = r.ReadInt32();
		unknownByte2 = r.ReadByte();
	}
}
