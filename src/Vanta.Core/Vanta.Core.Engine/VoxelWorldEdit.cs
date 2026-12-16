using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public struct VoxelWorldEdit
{
	public VoxelWorldEditFlags Flags;

	public VoxelWorldEditType Type;

	public Vector3D Position;

	public Vector3 Normal;

	public float Radius;

	public float Amount;

	public float Falloff;

	public Colour Colour;

	public Colour MaterialIndices;

	public Colour MaterialWeights;
}
