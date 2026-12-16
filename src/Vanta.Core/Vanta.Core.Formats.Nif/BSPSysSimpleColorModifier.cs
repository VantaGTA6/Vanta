using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSPSysSimpleColorModifier : NiPSysModifier
{
	public float fadeInPercent;

	public float fadeOutPercent;

	public float color1EndPercent;

	public float color1StartPercent;

	public float color2EndPercent;

	public float color2StartPercent;

	public Vector4 color1;

	public Vector4 color2;

	public Vector4 color3;

	public short[] unknownShorts;

	public override void Read(NifReader r)
	{
		base.Read(r);
		fadeInPercent = r.ReadSingle();
		fadeOutPercent = r.ReadSingle();
		color1EndPercent = r.ReadSingle();
		color1StartPercent = r.ReadSingle();
		color2EndPercent = r.ReadSingle();
		color2StartPercent = r.ReadSingle();
		color1 = r.ReadVector4();
		color2 = r.ReadVector4();
		color3 = r.ReadVector4();
		if (r.UserVersion2 == 155)
		{
			unknownShorts = r.ReadShorts(26u);
		}
	}
}
