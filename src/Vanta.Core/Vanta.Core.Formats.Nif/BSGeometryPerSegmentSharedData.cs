namespace Vanta.Core.Formats.Nif;

public class BSGeometryPerSegmentSharedData : INifReadable
{
	public uint userIndex;

	public uint boneID;

	public uint numCutOffsets;

	public float[] cutOffsets;

	public void Read(NifReader r)
	{
		userIndex = r.ReadUInt32();
		boneID = r.ReadUInt32();
		numCutOffsets = r.ReadUInt32();
		cutOffsets = r.ReadFloats(numCutOffsets);
	}
}
