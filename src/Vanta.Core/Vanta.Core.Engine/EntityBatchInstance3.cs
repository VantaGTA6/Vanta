using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public struct EntityBatchInstance3
{
	public Vector4 Position;

	public Vector4 Extents;

	public Vector4 Colour;

	public Vector4 Params;

	public Vector3 GetPosition()
	{
		return Position.XYZ();
	}
}
