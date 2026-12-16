namespace Vanta.Core.Formats.Nif;

public class BSStripPSysData : NiPSysData
{
	public short unknownShort5;

	public byte unknownByte6;

	public int unknownInt7;

	public float unknownFloat8;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknownShort5 = r.ReadInt16();
		unknownByte6 = r.ReadByte();
		unknownInt7 = r.ReadInt32();
		unknownFloat8 = r.ReadSingle();
	}
}
