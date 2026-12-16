namespace Vanta.Core.Formats.Nif;

public class NiBoneLODController : NiTimeController
{
	public uint unknownInt1;

	public uint numNodeGroups;

	public uint numNodeGroups2;

	public NodeGroup[] nodeGroups;

	public uint numShapeGroups;

	public SkinShapeGroup[] shapeGroups1;

	public uint numShapeGroups2;

	public NiPtr<NiTriBasedGeom>[] shapeGroups2;

	public int unknownInt2;

	public int unknownInt3;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknownInt1 = r.ReadUInt32();
		numNodeGroups = r.ReadUInt32();
		numNodeGroups2 = r.ReadUInt32();
		nodeGroups = r.ReadNifArray<NodeGroup>(numNodeGroups);
		if (r.Version >= NiFileVersion.V4_2_2_0 && r.UserVersion == 0)
		{
			numShapeGroups = r.ReadUInt32();
		}
		if (r.Version >= NiFileVersion.V10_2_0_0 && r.Version <= NiFileVersion.V10_2_0_0 && r.UserVersion == 1)
		{
			numShapeGroups = r.ReadUInt32();
		}
		if (r.Version >= NiFileVersion.V4_2_2_0 && r.UserVersion == 0)
		{
			shapeGroups1 = r.ReadNifArray<SkinShapeGroup>(numShapeGroups);
		}
		if (r.Version >= NiFileVersion.V10_2_0_0 && r.Version <= NiFileVersion.V10_2_0_0 && r.UserVersion == 1)
		{
			shapeGroups1 = r.ReadNifArray<SkinShapeGroup>(numShapeGroups);
		}
		if (r.Version >= NiFileVersion.V4_2_2_0 && r.UserVersion == 0)
		{
			numShapeGroups2 = r.ReadUInt32();
		}
		if (r.Version >= NiFileVersion.V10_2_0_0 && r.Version <= NiFileVersion.V10_2_0_0 && r.UserVersion == 1)
		{
			numShapeGroups2 = r.ReadUInt32();
		}
		if (r.Version >= NiFileVersion.V4_2_2_0 && r.UserVersion == 0)
		{
			shapeGroups2 = r.ReadPtrArr<NiTriBasedGeom>(numShapeGroups2);
		}
		if (r.Version >= NiFileVersion.V10_2_0_0 && r.Version <= NiFileVersion.V10_2_0_0 && r.UserVersion == 1)
		{
			shapeGroups2 = r.ReadPtrArr<NiTriBasedGeom>(numShapeGroups2);
		}
		if (r.Version >= NiFileVersion.V20_3_0_9 && r.Version <= NiFileVersion.V20_3_0_9 && r.UserVersion == 131072)
		{
			unknownInt2 = r.ReadInt32();
			unknownInt3 = r.ReadInt32();
		}
	}
}
