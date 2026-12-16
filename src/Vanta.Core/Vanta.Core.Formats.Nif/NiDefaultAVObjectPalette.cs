namespace Vanta.Core.Formats.Nif;

public class NiDefaultAVObjectPalette : NiAVObjectPalette
{
	public uint unknownInt;

	public uint numObjs;

	public AVObject[] objs;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknownInt = r.ReadUInt32();
		numObjs = r.ReadUInt32();
		objs = r.ReadNifArray<AVObject>(numObjs);
	}
}
