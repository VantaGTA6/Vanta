namespace Vanta.Core.Formats.Nif;

public class bhkNiCollisionObject : NiCollisionObject
{
	public ushort flags;

	public NiPtr<NiObject> body;

	public override void Read(NifReader r)
	{
		base.Read(r);
		flags = r.ReadUInt16();
		body = r.ReadPtr<NiObject>();
	}
}
