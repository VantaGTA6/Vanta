namespace Vanta.Core.Formats.Nif;

public class BSEffectShaderPropertyColorController : NiFloatInterpController
{
	public EffectShaderControlledColor targetColor;

	public override void Read(NifReader r)
	{
		base.Read(r);
		targetColor = (EffectShaderControlledColor)r.ReadUInt32();
	}
}
