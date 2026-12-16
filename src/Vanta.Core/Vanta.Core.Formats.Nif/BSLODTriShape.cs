namespace Vanta.Core.Formats.Nif;

public class BSLODTriShape : NiTriBasedGeom
{
	public uint level0Size;

	public uint level1Size;

	public uint level2Size;

	public override void Read(NifReader r)
	{
		base.Read(r);
		level0Size = r.ReadUInt32();
		level1Size = r.ReadUInt32();
		level2Size = r.ReadUInt32();
	}
}
