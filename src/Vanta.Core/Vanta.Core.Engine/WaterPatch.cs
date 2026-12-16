using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public struct WaterPatch
{
	public WaterPatchShape Shape;

	public Vector2 Min;

	public Vector2 Max;

	public float Height;

	public int ID;

	public BoundingBox Box => new BoundingBox(new Vector3(Min, Height), new Vector3(Max, Height));

	public override string ToString()
	{
		return $"{Shape} - H:{Height}; Min:{Min}; Max:{Max}";
	}
}
