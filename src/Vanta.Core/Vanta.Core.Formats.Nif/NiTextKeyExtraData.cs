namespace Vanta.Core.Formats.Nif;

public class NiTextKeyExtraData : NiExtraData
{
	public uint unknownInt1;

	public uint numTextKeys;

	public NiKeyIndexString[] textKeys;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version <= NiFileVersion.V4_2_2_0)
		{
			unknownInt1 = r.ReadUInt32();
		}
		numTextKeys = r.ReadUInt32();
		textKeys = r.ReadNifArray<NiKeyIndexString>(numTextKeys);
	}

	public override string ToString()
	{
		return base.ToString() + " : Count: " + numTextKeys;
	}
}
