namespace Vanta.Core.Formats.Nif;

public class BSPSysLODModifier : NiPSysModifier
{
	public float unknownFloat1;

	public float unknownFloat2;

	public float unknownFloat3;

	public float unknownFloat4;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknownFloat1 = r.ReadSingle();
		unknownFloat2 = r.ReadSingle();
		unknownFloat3 = r.ReadSingle();
		unknownFloat4 = r.ReadSingle();
	}
}
