using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiPSysDragModifier : NiPSysModifier
{
	public NiPtr<NiObject> parent;

	public Vector3 dragAxis;

	public float percentage;

	public float range;

	public float rangeFalloff;

	public override void Read(NifReader r)
	{
		base.Read(r);
		parent = r.ReadPtr<NiObject>();
		dragAxis = r.ReadVector3();
		percentage = r.ReadSingle();
		range = r.ReadSingle();
		rangeFalloff = r.ReadSingle();
	}
}
