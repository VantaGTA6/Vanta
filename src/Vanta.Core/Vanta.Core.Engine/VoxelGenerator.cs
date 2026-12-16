using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public abstract class VoxelGenerator
{
	public VoxelWorld VoxelWorld;

	public abstract void GetSize(out Vector3D min, out Vector3D max, out float voxelSize);

	public abstract void GetValues(VoxelWorldChunk chunk, float[] values, bool forceCreate, out bool isEmpty);

	public abstract void GetMaterial(VoxelWorldChunk chunk, in Vector3 vp, out VoxelMaterial m);
}
