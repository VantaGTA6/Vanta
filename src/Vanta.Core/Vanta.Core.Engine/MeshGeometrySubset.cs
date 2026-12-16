namespace Vanta.Core.Engine;

public class MeshGeometrySubset
{
	public int UndoVersion;

	public (int, byte[])[] Vertices;

	public (int, ushort)[] Indices;

	public (int, MeshPolygon)[] Polygons;
}
