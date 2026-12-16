namespace Vanta.Core.Formats.Nif;

public class NiPSysBoundUpdateModifier : NiPSysModifier
{
	public ushort updateSkip;

	public override void Read(NifReader r)
	{
		base.Read(r);
		updateSkip = r.ReadUInt16();
	}
}
