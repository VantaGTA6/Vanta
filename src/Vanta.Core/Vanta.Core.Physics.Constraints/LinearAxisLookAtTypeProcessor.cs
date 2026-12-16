using System.Numerics;
using BepuPhysics.Constraints;

namespace Vanta.Core.Physics.Constraints;

public class LinearAxisLookAtTypeProcessor : ThreeBodyTypeProcessor<LinearAxisLookAtPrestepData, Vector<float>, LinearAxisLookAtFunctions, AccessAll, AccessAll, AccessAll, AccessAll, AccessAll, AccessAll>
{
	public const int BatchTypeId = 57;
}
