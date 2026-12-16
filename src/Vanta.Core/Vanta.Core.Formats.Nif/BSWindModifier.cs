namespace Vanta.Core.Formats.Nif;

public class BSWindModifier : NiPSysModifier
{
	public float strength;

	public override void Read(NifReader r)
	{
		base.Read(r);
		strength = r.ReadSingle();
	}
}
