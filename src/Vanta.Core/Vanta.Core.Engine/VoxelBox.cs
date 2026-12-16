using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public struct VoxelBox
{
	public Vector3I Min;

	public int LOD;

	public Vector3I Max;

	public int Stride;
}
