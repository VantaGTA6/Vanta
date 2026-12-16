namespace Vanta.Core.Formats.Nif;

public class NiPathInterpolator : NiKeyBasedInterpolator
{
	public ushort unknownShort;

	public uint unknownInt;

	public float unknownFloat1;

	public float unknownFloat2;

	public ushort unknownShort2;

	public NiPtr<NiPosData> posData;

	public NiPtr<NiFloatData> floatData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknownShort = r.ReadUInt16();
		unknownInt = r.ReadUInt32();
		unknownFloat1 = r.ReadSingle();
		unknownFloat2 = r.ReadSingle();
		unknownShort2 = r.ReadUInt16();
		posData = r.ReadPtr<NiPosData>();
		floatData = r.ReadPtr<NiFloatData>();
	}
}
