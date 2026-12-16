namespace Vanta.Core.Formats.Nif;

public class bhkLimitedHingeConstraint : bhkConstraint
{
	public LimitedHingeDescriptor limitedHinge;

	public override void Read(NifReader r)
	{
		base.Read(r);
		limitedHinge = r.ReadNif<LimitedHingeDescriptor>();
	}
}
