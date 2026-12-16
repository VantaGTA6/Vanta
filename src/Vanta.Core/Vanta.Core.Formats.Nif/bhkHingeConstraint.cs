namespace Vanta.Core.Formats.Nif;

public class bhkHingeConstraint : bhkConstraint
{
	public HingeDescriptor hinge;

	public override void Read(NifReader r)
	{
		base.Read(r);
		hinge = r.ReadNif<HingeDescriptor>();
	}
}
