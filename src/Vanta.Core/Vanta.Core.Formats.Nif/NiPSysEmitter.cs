using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiPSysEmitter : NiPSysModifier
{
	public float speed;

	public float speedVariation;

	public float declination;

	public float declinationVariation;

	public float planarAngle;

	public float planarAngleVariation;

	public Vector4 initialColor;

	public float initialRadius;

	public float radiusVariation;

	public float lifeSpan;

	public float lifeSpanVariation;

	public override void Read(NifReader r)
	{
		base.Read(r);
		speed = r.ReadSingle();
		speedVariation = r.ReadSingle();
		declination = r.ReadSingle();
		declinationVariation = r.ReadSingle();
		planarAngle = r.ReadSingle();
		planarAngleVariation = r.ReadSingle();
		initialColor = r.ReadVector4();
		initialRadius = r.ReadSingle();
		if (r.Version >= NiFileVersion.V10_4_0_1)
		{
			radiusVariation = r.ReadSingle();
		}
		lifeSpan = r.ReadSingle();
		lifeSpanVariation = r.ReadSingle();
	}
}
