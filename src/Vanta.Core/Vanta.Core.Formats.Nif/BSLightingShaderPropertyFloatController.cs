namespace Vanta.Core.Formats.Nif;

public class BSLightingShaderPropertyFloatController : NiFloatInterpController
{
	public LightingShaderControlledVariable targetVariable;

	public override void Read(NifReader r)
	{
		base.Read(r);
		targetVariable = (LightingShaderControlledVariable)r.ReadUInt32();
	}
}
