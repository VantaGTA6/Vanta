namespace Vanta.Core.Formats.Nif;

public class NiPointLight : NiLight
{
	public float constantAttenuation;

	public float linearAttenuation;

	public float quadraticAttenuation;

	public override void Read(NifReader r)
	{
		base.Read(r);
		constantAttenuation = r.ReadSingle();
		linearAttenuation = r.ReadSingle();
		quadraticAttenuation = r.ReadSingle();
	}
}
