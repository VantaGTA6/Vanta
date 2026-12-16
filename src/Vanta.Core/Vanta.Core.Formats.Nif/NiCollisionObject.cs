namespace Vanta.Core.Formats.Nif;

public class NiCollisionObject : NiObject
{
	public NiPtr<NiAVObject> target;

	public override void Read(NifReader r)
	{
		base.Read(r);
		target = r.ReadPtr<NiAVObject>();
	}
}
