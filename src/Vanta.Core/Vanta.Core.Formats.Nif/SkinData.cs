using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class SkinData
{
	public SkinTransform skinTransform;

	public Vector3 boundingSphereOffset;

	public float boundingSphereRadius;

	public ushort[] unknown13Shorts;

	public ushort numVertices;

	public SkinWeight[] vertexWeights;

	public void Read(NifReader r, byte hasVertexWeights)
	{
		skinTransform = r.ReadNif<SkinTransform>();
		boundingSphereOffset = r.ReadVector3();
		boundingSphereRadius = r.ReadSingle();
		if (r.Version >= NiFileVersion.V20_3_0_9 && r.Version <= NiFileVersion.V20_3_0_9 && r.UserVersion == 131072)
		{
			unknown13Shorts = r.ReadUshorts(13u);
		}
		numVertices = r.ReadUInt16();
		if (r.Version <= NiFileVersion.V4_2_1_0)
		{
			vertexWeights = r.ReadNifArray<SkinWeight>(numVertices);
		}
		if (r.Version >= NiFileVersion.V4_2_2_0 && hasVertexWeights != 0)
		{
			vertexWeights = r.ReadNifArray<SkinWeight>(numVertices);
		}
	}
}
