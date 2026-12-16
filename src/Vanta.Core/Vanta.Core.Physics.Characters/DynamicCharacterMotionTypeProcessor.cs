using BepuPhysics.Constraints;

namespace Vanta.Core.Physics.Characters;

public class DynamicCharacterMotionTypeProcessor : TwoBodyTypeProcessor<DynamicCharacterMotionPrestep, CharacterMotionAccumulatedImpulse, DynamicCharacterMotionFunctions, AccessAll, AccessAll, AccessAll, AccessAll>
{
	public const int BatchTypeId = 51;
}
