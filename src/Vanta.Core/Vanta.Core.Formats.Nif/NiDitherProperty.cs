namespace Vanta.Core.Formats.Nif;

public class NiDitherProperty : NiProperty
{
	public ushort flags;

	public override void Read(NifReader r)
	{
		base.Read(r);
		flags = r.ReadUInt16();
	}
}
