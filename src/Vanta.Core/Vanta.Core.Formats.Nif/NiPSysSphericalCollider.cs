namespace Vanta.Core.Formats.Nif;

public class NiPSysSphericalCollider : NiPSysCollider
{
	public float radius;

	public override void Read(NifReader r)
	{
		base.Read(r);
		radius = r.ReadSingle();
	}
}
