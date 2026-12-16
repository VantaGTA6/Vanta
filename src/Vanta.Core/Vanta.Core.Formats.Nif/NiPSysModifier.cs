namespace Vanta.Core.Formats.Nif;

public class NiPSysModifier : NiObject
{
	public string name;

	public uint order;

	public NiPtr<NiParticleSystem> target;

	public bool active;

	public override void Read(NifReader r)
	{
		base.Read(r);
		name = r.ReadIndexString();
		order = r.ReadUInt32();
		target = r.ReadPtr<NiParticleSystem>();
		active = r.ReadBoolNi();
	}

	public override string ToString()
	{
		return GetType().Name + " : " + (name ?? "(no name)");
	}
}
