namespace Vanta.Core.Formats.Nif;

public class BSGeometrySegmentData : INifReadable
{
	public byte flags;

	public uint startIndex;

	public uint numPrimitives;

	public uint parentArrayIndex;

	public uint numSubSegments;

	public BSGeometrySubSegment[] subSegments;

	public void Read(NifReader r)
	{
		if (r.UserVersion2 < 130)
		{
			flags = r.ReadByte();
		}
		startIndex = r.ReadUInt32();
		numPrimitives = r.ReadUInt32();
		if (r.UserVersion2 >= 130)
		{
			parentArrayIndex = r.ReadUInt32();
			numSubSegments = r.ReadUInt32();
			subSegments = r.ReadStructs<BSGeometrySubSegment>((int)numSubSegments);
		}
	}
}
