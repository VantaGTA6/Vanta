namespace Vanta.Core.Formats.Nif;

public class BSMasterParticleSystem : NiNode
{
	public ushort maxEmitterObjects;

	public uint numParticleSystems;

	public NiPtr<NiAVObject>[] particleSystems;

	public override void Read(NifReader r)
	{
		base.Read(r);
		maxEmitterObjects = r.ReadUInt16();
		numParticleSystems = r.ReadUInt32();
		particleSystems = r.ReadPtrArr<NiAVObject>(numParticleSystems);
	}
}
