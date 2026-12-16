namespace Vanta.Core.Formats.Nif;

public class BSSubIndexTriShape : BSTriShape
{
	public uint numPrimitives;

	public uint numSegments;

	public uint totalSegments;

	public BSGeometrySegmentData[] segments;

	public BSGeometrySegmentSharedData segmentData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.UserVersion2 >= 130)
		{
			if (dataSize != 0)
			{
				numPrimitives = r.ReadUInt32();
				numSegments = r.ReadUInt32();
				totalSegments = r.ReadUInt32();
				segments = r.ReadNifArray<BSGeometrySegmentData>(numSegments);
				if (numSegments < totalSegments)
				{
					segmentData = r.ReadNif<BSGeometrySegmentSharedData>();
				}
			}
		}
		else if (r.UserVersion2 == 100)
		{
			numSegments = r.ReadUInt32();
			segments = r.ReadNifArray<BSGeometrySegmentData>(numSegments);
		}
	}
}
