namespace Vanta.Core.Formats.Nif;

public class NiTriStripsData : NiTriBasedGeomData
{
	public ushort numStrips;

	public ushort[] stripLengths;

	public bool hasPoints;

	public ushort[][] points;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numStrips = r.ReadUInt16();
		stripLengths = r.ReadUshorts(numStrips);
		if (r.Version <= NiFileVersion.V10_0_1_2)
		{
			points = new ushort[numStrips][];
			for (uint num = 0u; num < points.Length; num++)
			{
				points[num] = r.ReadUshorts(stripLengths[num]);
			}
		}
		if (r.Version < NiFileVersion.V10_0_1_3)
		{
			return;
		}
		hasPoints = r.ReadBoolNi();
		if (hasPoints)
		{
			points = new ushort[numStrips][];
			for (uint num2 = 0u; num2 < points.Length; num2++)
			{
				points[num2] = r.ReadUshorts(stripLengths[num2]);
			}
		}
	}
}
