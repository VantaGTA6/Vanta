namespace Vanta.Core.Formats.Nif;

public class NiBSplineBasisData : NiObject
{
	public uint numControlPoints;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numControlPoints = r.ReadUInt32();
	}
}
