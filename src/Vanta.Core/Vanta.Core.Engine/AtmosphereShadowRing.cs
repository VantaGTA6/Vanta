using System.Numerics;

namespace Vanta.Core.Engine;

public struct AtmosphereShadowRing
{
	public Vector3 CameraRel;

	public float InnerRad;

	public float OuterRad;

	public float CurrentT;

	public float Thickness;

	public float Density;

	public Vector4 NoiseCoord1;

	public Vector3 Normal;

	public float Pad1;
}
