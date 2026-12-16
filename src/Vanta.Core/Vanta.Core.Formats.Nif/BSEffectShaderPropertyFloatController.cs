namespace Vanta.Core.Formats.Nif;

public class BSEffectShaderPropertyFloatController : NiFloatInterpController
{
	public EffectShaderControlledVariable targetVariable;

	public override void Read(NifReader r)
	{
		base.Read(r);
		targetVariable = (EffectShaderControlledVariable)r.ReadUInt32();
	}
}
