namespace Vanta.Core.Formats.Nif;

public class NiPSysColliderManager : NiPSysModifier
{
	public NiPtr<NiPSysCollider> collider;

	public override void Read(NifReader r)
	{
		base.Read(r);
		collider = r.ReadPtr<NiPSysCollider>();
	}
}
