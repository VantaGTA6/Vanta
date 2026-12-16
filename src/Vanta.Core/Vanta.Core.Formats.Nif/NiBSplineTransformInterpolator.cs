namespace Vanta.Core.Formats.Nif;

public class NiBSplineTransformInterpolator : NiBSplineInterpolator
{
	public NiQuatTransform transform;

	public uint translationHandle;

	public uint rotationHandle;

	public uint scaleHandle;

	public override void Read(NifReader r)
	{
		base.Read(r);
		transform = r.ReadNif<NiQuatTransform>();
		translationHandle = r.ReadUInt32();
		rotationHandle = r.ReadUInt32();
		scaleHandle = r.ReadUInt32();
	}
}
