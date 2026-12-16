using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public class VoxelWorldChunk
{
	public Vector4I ID;

	public VoxelBox Box;

	public VoxelMesh Mesh;

	public Entity VisEntityActive;

	public Entity VisEntityUpdate;

	public Entity PhysEntityActive;

	public Entity PhysEntityUpdate;

	public float[] Values;

	public bool IsInvalidated;

	public bool IsEdited;

	public bool IsEmpty;

	public Vector3 EdgeFactorsP;

	public Vector3 EdgeFactorsN;

	public Vector3 EdgeFactorsPRender;

	public Vector3 EdgeFactorsNRender;
}
