namespace Vanta.Core.Formats.Nif;

public class NiBSplineCompTransformInterpolator : NiBSplineTransformInterpolator
{
	public float translationOffset;

	public float translationHalfRange;

	public float rotationOffset;

	public float rotationHalfRange;

	public float scaleOffset;

	public float scaleHalfRange;

	public override void Read(NifReader r)
	{
		base.Read(r);
		translationOffset = r.ReadSingle();
		translationHalfRange = r.ReadSingle();
		rotationOffset = r.ReadSingle();
		rotationHalfRange = r.ReadSingle();
		scaleOffset = r.ReadSingle();
		scaleHalfRange = r.ReadSingle();
	}
}
