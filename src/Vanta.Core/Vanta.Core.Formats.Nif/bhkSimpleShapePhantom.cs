namespace Vanta.Core.Formats.Nif;

public class bhkSimpleShapePhantom : bhkShapePhantom
{
	public float[] unknownFloats;

	public float[] unknownFloats2;

	public float unknownFloat;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknownFloats = r.ReadFloats(2u);
		unknownFloats2 = r.ReadFloats(15u);
		unknownFloat = r.ReadSingle();
	}
}
