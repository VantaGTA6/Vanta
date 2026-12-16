namespace Vanta.Core.Formats.Nif;

public class NiBlendFloatInterpolator : NiBlendInterpolator
{
	public float floatValue;

	public override void Read(NifReader r)
	{
		base.Read(r);
		floatValue = r.ReadSingle();
	}
}
