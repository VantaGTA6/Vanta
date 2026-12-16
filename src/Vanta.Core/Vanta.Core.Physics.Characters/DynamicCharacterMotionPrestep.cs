using System.Numerics;
using BepuUtilities;

namespace Vanta.Core.Physics.Characters;

public struct DynamicCharacterMotionPrestep
{
	public QuaternionWide SurfaceBasis;

	public Vector<float> MaximumHorizontalForce;

	public Vector<float> MaximumVerticalForce;

	public Vector<float> Depth;

	public Vector2Wide TargetVelocity;

	public Vector3Wide OffsetFromCharacter;

	public Vector3Wide OffsetFromSupport;
}
