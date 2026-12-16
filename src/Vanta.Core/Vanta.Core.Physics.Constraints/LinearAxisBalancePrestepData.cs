using System.Numerics;
using BepuPhysics.Constraints;
using BepuUtilities;

namespace Vanta.Core.Physics.Constraints;

public struct LinearAxisBalancePrestepData
{
	public Vector3Wide LocalPlaneNormal;

	public Vector3Wide LocalOffsetB;

	public Vector3Wide LocalOffsetC;

	public Vector<float> TargetFraction;

	public ServoSettingsWide ServoSettings;

	public SpringSettingsWide SpringSettings;
}
