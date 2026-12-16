namespace Vanta.Core.Formats.Nif;

public class BSGeometrySegmentSharedData : INifReadable
{
	public uint numSegments;

	public uint totalSegments;

	public uint[] segmentStarts;

	public BSGeometryPerSegmentSharedData[] perSegmentData;

	public string ssfFile;

	public void Read(NifReader r)
	{
		numSegments = r.ReadUInt32();
		totalSegments = r.ReadUInt32();
		segmentStarts = r.ReadUints(numSegments);
		perSegmentData = r.ReadNifArray<BSGeometryPerSegmentSharedData>(totalSegments);
		ssfFile = r.ReadString2bLen();
	}
}
