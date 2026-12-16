namespace Vanta.Core.Formats.Nif;

public class NiPSysAgeDeathModifier : NiPSysModifier
{
	public bool spawnOnDeath;

	public NiPtr<NiPSysSpawnModifier> spawnModifier;

	public override void Read(NifReader r)
	{
		base.Read(r);
		spawnOnDeath = r.ReadBoolNi();
		spawnModifier = r.ReadPtr<NiPSysSpawnModifier>();
	}
}
