namespace Vanta.Core.Formats.Nif;

public class NiPSysMeshUpdateModifier : NiPSysModifier
{
	public uint numMeshes;

	public NiPtr<NiAVObject>[] meshes;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numMeshes = r.ReadUInt32();
		meshes = r.ReadPtrArr<NiAVObject>(numMeshes);
	}
}
