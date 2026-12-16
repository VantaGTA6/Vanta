using System.Numerics;
using BepuPhysics.Constraints;
using BepuUtilities;

namespace Vanta.Core.Physics.Constraints;

public struct LinearAxisLookAtPrestepData
{
	public Vector3Wide LocalAxisA;

	public Vector3Wide LocalOffsetB;

	public Vector3Wide LocalOffsetC;

	public Vector<float> TargetOffset;

	public ServoSettingsWide ServoSettings;

	public SpringSettingsWide SpringSettings;
}
