namespace Vanta.Core.Formats.Nif;

public class NiBSplineData : NiObject
{
	public uint numFloatControlPoints;

	public float[] floatControlPoints;

	public uint numCompactControlPoints;

	public short[] compactControlPoints;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numFloatControlPoints = r.ReadUInt32();
		floatControlPoints = r.ReadFloats(numFloatControlPoints);
		numCompactControlPoints = r.ReadUInt32();
		compactControlPoints = r.ReadShorts(numCompactControlPoints);
	}
}
