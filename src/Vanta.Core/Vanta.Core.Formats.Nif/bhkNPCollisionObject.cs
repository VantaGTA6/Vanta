namespace Vanta.Core.Formats.Nif;

public class bhkNPCollisionObject : bhkCollisionObject
{
	public uint bodyID;

	public override void Read(NifReader r)
	{
		base.Read(r);
		bodyID = r.ReadUInt32();
	}
}
