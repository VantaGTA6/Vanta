namespace Vanta.Core.Formats.Nif;

public class bhkRagdollConstraint : bhkConstraint
{
	public RagdollDescriptor ragdoll;

	public override void Read(NifReader r)
	{
		base.Read(r);
		ragdoll = r.ReadNif<RagdollDescriptor>();
	}
}
