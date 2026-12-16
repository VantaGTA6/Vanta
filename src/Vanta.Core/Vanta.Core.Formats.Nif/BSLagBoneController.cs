namespace Vanta.Core.Formats.Nif;

public class BSLagBoneController : NiTimeController
{
	public float linearVelocity;

	public float linearRotation;

	public float maximumDistance;

	public override void Read(NifReader r)
	{
		base.Read(r);
		linearVelocity = r.ReadSingle();
		linearRotation = r.ReadSingle();
		maximumDistance = r.ReadSingle();
	}
}
