namespace Vanta.Core.Formats.Nif;

public class BSParentVelocityModifier : NiPSysModifier
{
	public float damping;

	public override void Read(NifReader r)
	{
		base.Read(r);
		damping = r.ReadSingle();
	}
}
