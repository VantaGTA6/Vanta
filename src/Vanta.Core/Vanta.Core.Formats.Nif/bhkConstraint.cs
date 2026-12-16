namespace Vanta.Core.Formats.Nif;

public class bhkConstraint : bhkSerializable
{
	public uint numEntities;

	public NiPtr<bhkEntity>[] entities;

	public uint priority;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numEntities = r.ReadUInt32();
		entities = r.ReadPtrArr<bhkEntity>(numEntities);
		priority = r.ReadUInt32();
	}
}
