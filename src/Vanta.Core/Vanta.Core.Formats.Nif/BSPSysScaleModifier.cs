namespace Vanta.Core.Formats.Nif;

public class BSPSysScaleModifier : NiPSysModifier
{
	public uint numFloats;

	public float[] floats;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numFloats = r.ReadUInt32();
		floats = r.ReadFloats(numFloats);
	}
}
