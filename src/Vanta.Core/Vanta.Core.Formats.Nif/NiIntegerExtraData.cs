namespace Vanta.Core.Formats.Nif;

public class NiIntegerExtraData : NiExtraData
{
	public uint integerData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		integerData = r.ReadUInt32();
	}

	public override string ToString()
	{
		return base.ToString() + " : " + integerData;
	}
}
