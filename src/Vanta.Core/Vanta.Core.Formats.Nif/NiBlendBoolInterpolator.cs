namespace Vanta.Core.Formats.Nif;

public class NiBlendBoolInterpolator : NiBlendInterpolator
{
	public byte boolValue;

	public override void Read(NifReader r)
	{
		base.Read(r);
		boolValue = r.ReadByte();
	}
}
