namespace Vanta.Core.Formats.Nif;

public class NiBooleanExtraData : NiExtraData
{
	public byte booleanData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		booleanData = r.ReadByte();
	}

	public override string ToString()
	{
		return base.ToString() + " : " + booleanData;
	}
}
