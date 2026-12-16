namespace Vanta.Core.Formats.Nif;

public class NiMorphData : NiObject
{
	public uint numMorphs;

	public uint numVertices;

	public byte relativeTargets;

	public Morph[] morphs;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numMorphs = r.ReadUInt32();
		numVertices = r.ReadUInt32();
		relativeTargets = r.ReadByte();
		morphs = new Morph[numMorphs];
		for (int i = 0; i < numMorphs; i++)
		{
			morphs[i] = new Morph(r, numVertices);
		}
	}
}
