using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiPSysMeshEmitter : NiPSysEmitter
{
	public uint numEmitterMeshes;

	public NiPtr<NiAVObject>[] emitterMeshes;

	public VelocityType initialVelocityType;

	public EmitFrom emissionType;

	public Vector3 emissionAxis;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numEmitterMeshes = r.ReadUInt32();
		emitterMeshes = r.ReadPtrArr<NiAVObject>(numEmitterMeshes);
		initialVelocityType = (VelocityType)r.ReadUInt32();
		emissionType = (EmitFrom)r.ReadUInt32();
		emissionAxis = r.ReadVector3();
	}
}
