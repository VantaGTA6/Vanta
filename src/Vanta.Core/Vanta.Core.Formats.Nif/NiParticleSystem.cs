using Vanta.Core.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiParticleSystem : NiParticles
{
	public BSVertexDesc bsVertexDesc;

	public ushort bsFarBegin;

	public ushort bsFarEnd;

	public ushort bsNearBegin;

	public ushort bsNearEnd;

	public NiPtr<NiPSysData> bsData;

	public bool worldSpace;

	public uint numModifiers;

	public NiPtr<NiPSysModifier>[] modifiers;

	public BoundingBox boundingBox2;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.UserVersion2 >= 83)
		{
			if (r.UserVersion2 >= 100)
			{
				bsVertexDesc = r.ReadUInt64();
				if (r.UserVersion2 == 155)
				{
					boundingBox2.Minimum = r.ReadVector3();
					boundingBox2.Maximum = r.ReadVector3();
				}
			}
			bsFarBegin = r.ReadUInt16();
			bsFarEnd = r.ReadUInt16();
			bsNearBegin = r.ReadUInt16();
			bsNearEnd = r.ReadUInt16();
			if (r.UserVersion2 >= 100)
			{
				bsData = r.ReadPtr<NiPSysData>();
			}
		}
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			worldSpace = r.ReadBoolNi();
			numModifiers = r.ReadUInt32();
			modifiers = r.ReadPtrArr<NiPSysModifier>(numModifiers);
		}
	}
}
