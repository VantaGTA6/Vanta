namespace Vanta.Core.Engine;

public enum MeshUpdateType
{
	Full,
	Transform,
	/// <summary>Same layout, count and textures: only the numbers of the vertices changed.</summary>
	Vertices
}
