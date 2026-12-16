namespace Vanta.Core.Formats.Nif;

public class bhkSphereRepShape : bhkShape
{
	public HavokMaterial material;

	public SkyrimHavokMaterial skyrimMaterial;

	public float radius;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.UserVersion < 12)
		{
			material = (HavokMaterial)r.ReadUInt32();
		}
		else
		{
			skyrimMaterial = (SkyrimHavokMaterial)r.ReadUInt32();
		}
		radius = r.ReadSingle();
	}
}
