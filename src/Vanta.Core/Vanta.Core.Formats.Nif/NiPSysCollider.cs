namespace Vanta.Core.Formats.Nif;

public class NiPSysCollider : NiObject
{
	public float bounce;

	public bool spawnOnCollide;

	public bool dieOnCollide;

	public NiPtr<NiPSysSpawnModifier> spawnModifier;

	public NiPtr<NiObject> parent;

	public NiPtr<NiObject> nextCollider;

	public NiPtr<NiNode> colliderObject;

	public override void Read(NifReader r)
	{
		base.Read(r);
		bounce = r.ReadSingle();
		spawnOnCollide = r.ReadBoolNi();
		dieOnCollide = r.ReadBoolNi();
		spawnModifier = r.ReadPtr<NiPSysSpawnModifier>();
		parent = r.ReadPtr<NiObject>();
		nextCollider = r.ReadPtr<NiObject>();
		colliderObject = r.ReadPtr<NiNode>();
	}
}
