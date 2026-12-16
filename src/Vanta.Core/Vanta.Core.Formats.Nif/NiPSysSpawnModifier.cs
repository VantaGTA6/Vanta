namespace Vanta.Core.Formats.Nif;

public class NiPSysSpawnModifier : NiPSysModifier
{
	public ushort numSpawnGenerations;

	public float percentageSpawned;

	public ushort minNumToSpawn;

	public ushort maxNumToSpawn;

	public float spawnSpeedChaos;

	public float spawnDirChaos;

	public float lifeSpan;

	public float lifeSpanVariation;

	public int unknownInt;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numSpawnGenerations = r.ReadUInt16();
		percentageSpawned = r.ReadSingle();
		minNumToSpawn = r.ReadUInt16();
		maxNumToSpawn = r.ReadUInt16();
		spawnSpeedChaos = r.ReadSingle();
		spawnDirChaos = r.ReadSingle();
		lifeSpan = r.ReadSingle();
		lifeSpanVariation = r.ReadSingle();
		if (r.Version >= NiFileVersion.V10_4_0_1 && r.Version <= NiFileVersion.V10_4_0_1)
		{
			unknownInt = r.ReadInt32();
		}
	}
}
