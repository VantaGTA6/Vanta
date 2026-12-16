using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public struct VoxelVertex
{
	public Vector4 Position0;

	public Vector4 Position1;

	public Vector3 Normal0;

	public Vector3 Normal1;

	public Colour Colour0;

	public Colour Colour1;

	public Colour MaterialIndices0;

	public Colour MaterialIndices1;

	public Colour MaterialWeights0;

	public Colour MaterialWeights1;

	public Vector4 EdgeFlags;
}
