namespace Vanta.Core.Formats.Nif;

public class MatchGroup : INifReadable
{
	public ushort numVertices;

	public ushort[] vertexIndices;

	public void Read(NifReader r)
	{
		numVertices = r.ReadUInt16();
		vertexIndices = r.ReadUshorts(numVertices);
	}
}
