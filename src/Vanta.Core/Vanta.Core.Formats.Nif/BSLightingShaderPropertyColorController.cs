namespace Vanta.Core.Formats.Nif;

public class BSLightingShaderPropertyColorController : NiFloatInterpController
{
	public LightingShaderControlledColor targetColor;

	public override void Read(NifReader r)
	{
		base.Read(r);
		targetColor = (LightingShaderControlledColor)r.ReadUInt32();
	}
}
