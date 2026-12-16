using System.Numerics;

namespace Vanta.Core.Rendering;

public struct CSMShadowmapFrustum
{
	public Vector3 Origin;

	public Quaternion Orientation;

	public float RightSlope;

	public float LeftSlope;

	public float TopSlope;

	public float BottomSlope;

	public float Near;

	public float Far;
}
