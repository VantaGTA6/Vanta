namespace Vanta.Core.Formats.Nif;

public class NiGeomMorpherController : NiInterpController
{
	public ushort extraFlags;

	public byte unknown2;

	public NiPtr<NiMorphData> data;

	public byte alwaysUpdate;

	public uint numInterpolators;

	public NiPtr<NiInterpolator>[] interpolators;

	public MorphWeight[] interpolatorWeights;

	public uint numUnknownInts;

	public uint[] unknownInts;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V10_0_1_2)
		{
			extraFlags = r.ReadUInt16();
		}
		data = r.ReadPtr<NiMorphData>();
		if (r.Version >= NiFileVersion.V4_0_0_2)
		{
			alwaysUpdate = r.ReadByte();
		}
		if (r.Version >= NiFileVersion.V10_1_0_106)
		{
			numInterpolators = r.ReadUInt32();
		}
		if (r.Version >= NiFileVersion.V10_1_0_106 && r.Version <= NiFileVersion.V20_0_0_5)
		{
			interpolators = r.ReadPtrArr<NiInterpolator>(numInterpolators);
		}
		if (r.Version >= NiFileVersion.V20_1_0_3)
		{
			interpolatorWeights = r.ReadNifArray<MorphWeight>(numInterpolators);
		}
		if (r.Version >= NiFileVersion.V10_2_0_0 && r.Version <= NiFileVersion.V20_0_0_5 && r.UserVersion2 >= 10)
		{
			_ = r.Version;
			_ = 335544324;
			numUnknownInts = r.ReadUInt32();
			unknownInts = r.ReadUints(numUnknownInts);
		}
		if (r.Version >= NiFileVersion.V20_2_0_7)
		{
			interpolators = new NiPtr<NiInterpolator>[numInterpolators];
			for (int i = 0; i < numInterpolators; i++)
			{
				interpolators[i] = interpolatorWeights[i].interpolator;
			}
			return;
		}
		interpolatorWeights = new MorphWeight[numInterpolators];
		for (int j = 0; j < numInterpolators; j++)
		{
			interpolatorWeights[j] = new MorphWeight();
			interpolatorWeights[j].interpolator = interpolators[j];
		}
	}
}
