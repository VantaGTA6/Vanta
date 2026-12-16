namespace Vanta.Core.Formats.Nif;

public class NiIntegersExtraData : NiExtraData
{
	public uint numIntegers;

	public uint[] integersData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numIntegers = r.ReadUInt32();
		integersData = r.ReadUints(numIntegers);
	}
}
