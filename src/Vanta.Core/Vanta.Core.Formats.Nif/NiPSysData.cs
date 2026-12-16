using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiPSysData : NiRotatingParticlesData
{
	public ParticleDesc[] particleDescriptions;

	public bool hasUnknownFloats3;

	public float[] unknownFloats3;

	public ushort unknownShort1;

	public ushort unknownShort2;

	public bool hasSubtextureOffsetUvs;

	public uint numSubtextureOffsetUvs;

	public float aspectRatio;

	public Vector4[] subtextureOffsetUvs;

	public uint unknownInt4;

	public uint unknownInt5;

	public uint unknownInt6;

	public ushort unknownShort3;

	public byte unknownByte4;

	public Vector3 unknownVector;

	public override void Read(NifReader r)
	{
		if (r.Version >= NiFileVersion.V20_2_0_7)
		{
			_ = r.UserVersion;
			_ = 11;
		}
		base.Read(r);
		if (r.Version < NiFileVersion.V20_2_0_7 || r.UserVersion < 11)
		{
			particleDescriptions = r.ReadNifArray<ParticleDesc>(numVertices);
		}
		if (r.Version >= NiFileVersion.V20_0_0_4 && (r.Version < NiFileVersion.V20_2_0_7 || r.UserVersion < 11))
		{
			hasUnknownFloats3 = r.ReadBoolNi();
			if (hasUnknownFloats3)
			{
				unknownFloats3 = r.ReadFloats(numVertices);
			}
		}
		if (r.Version < NiFileVersion.V20_2_0_7 || r.UserVersion != 11)
		{
			unknownShort1 = r.ReadUInt16();
			unknownShort2 = r.ReadUInt16();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7 && r.UserVersion >= 12)
		{
			hasSubtextureOffsetUvs = r.ReadBoolNi();
			numSubtextureOffsetUvs = r.ReadUInt32();
			aspectRatio = r.ReadSingle();
			if (hasSubtextureOffsetUvs)
			{
				subtextureOffsetUvs = r.ReadVector4s(numSubtextureOffsetUvs);
			}
			unknownInt4 = r.ReadUInt32();
			unknownInt5 = r.ReadUInt32();
			unknownInt6 = r.ReadUInt32();
			unknownShort3 = r.ReadUInt16();
			if (r.UserVersion2 == 155)
			{
				unknownVector = r.ReadVector3();
			}
			unknownByte4 = r.ReadByte();
		}
	}
}
