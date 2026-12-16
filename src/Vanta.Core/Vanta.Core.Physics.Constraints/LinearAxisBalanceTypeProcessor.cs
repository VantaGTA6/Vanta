using System.Numerics;
using BepuPhysics.Constraints;

namespace Vanta.Core.Physics.Constraints;

public class LinearAxisBalanceTypeProcessor : ThreeBodyTypeProcessor<LinearAxisBalancePrestepData, Vector<float>, LinearAxisBalanceFunctions, AccessAll, AccessAll, AccessAll, AccessAll, AccessAll, AccessAll>
{
	public const int BatchTypeId = 56;
}
