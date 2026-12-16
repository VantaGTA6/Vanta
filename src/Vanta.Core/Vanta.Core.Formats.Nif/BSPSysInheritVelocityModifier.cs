namespace Vanta.Core.Formats.Nif;

public class BSPSysInheritVelocityModifier : NiPSysModifier
{
	public uint unknownInt1;

	public float unknownFloat1;

	public float unknownFloat2;

	public float unknownFloat3;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknownInt1 = r.ReadUInt32();
		unknownFloat1 = r.ReadSingle();
		unknownFloat2 = r.ReadSingle();
		unknownFloat3 = r.ReadSingle();
	}
}
