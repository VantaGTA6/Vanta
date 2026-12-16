using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class Morph
{
	public string frameName;

	public uint numKeys;

	public KeyType interpolation;

	public Key<float>[] keys;

	public float legacyWeight;

	public Vector3[] vectors;

	public Morph(NifReader r, uint numVertices)
	{
		if (r.Version >= NiFileVersion.V10_1_0_106)
		{
			frameName = r.ReadIndexString();
		}
		if (r.Version <= NiFileVersion.V10_1_0_0)
		{
			numKeys = r.ReadUInt32();
			interpolation = (KeyType)r.ReadUInt32();
			keys = new Key<float>[numKeys];
			for (int i = 0; i < numKeys; i++)
			{
				keys[i] = new Key<float>(r, (NifReader rdr) => rdr.ReadSingle(), interpolation);
			}
		}
		if (r.Version >= NiFileVersion.V10_1_0_104 && r.Version <= NiFileVersion.V20_1_0_2 && r.UserVersion2 < 10)
		{
			legacyWeight = r.ReadSingle();
		}
		vectors = r.ReadVector3s(numVertices);
	}
}
