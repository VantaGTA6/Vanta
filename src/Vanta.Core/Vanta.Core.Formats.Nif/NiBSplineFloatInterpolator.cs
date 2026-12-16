namespace Vanta.Core.Formats.Nif;

public class NiBSplineFloatInterpolator : NiBSplineInterpolator
{
	public float value;

	public uint handle;

	public override void Read(NifReader r)
	{
		base.Read(r);
		value = r.ReadSingle();
		handle = r.ReadUInt32();
	}
}
