namespace Vanta.Core.Formats.Nif;

public class BSDismemberSkinInstance : NiSkinInstance
{
	public uint numPartitions;

	public BodyPartList[] partitions;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numPartitions = r.ReadUInt32();
		partitions = r.ReadNifArray<BodyPartList>(numPartitions);
	}
}
