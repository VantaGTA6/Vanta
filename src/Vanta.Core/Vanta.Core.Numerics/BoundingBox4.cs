using System.Numerics;

namespace Vanta.Core.Numerics;

public struct BoundingBox4
{
	public Vector4 Min { get; set; }

	public Vector4 Max { get; set; }

	public BoundingBox4(BoundingBox box)
	{
		Min = new Vector4(box.Minimum, 0f);
		Max = new Vector4(box.Maximum, 0f);
	}

	public BoundingBox4(Vector4 min, Vector4 max)
	{
		Min = min;
		Max = max;
	}

	public BoundingBox ToBoundingBox()
	{
		return new BoundingBox(Min.XYZ(), Max.XYZ());
	}

	public override string ToString()
	{
		return "Min: " + Min.ToString() + ", Max: " + Max;
	}
}
