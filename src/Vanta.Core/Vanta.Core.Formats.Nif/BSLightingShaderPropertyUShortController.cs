namespace Vanta.Core.Formats.Nif;

public class BSLightingShaderPropertyUShortController : NiFloatInterpController
{
	public uint typeOfControlledVariable;

	public override void Read(NifReader r)
	{
		base.Read(r);
		typeOfControlledVariable = r.ReadUInt32();
	}
}
