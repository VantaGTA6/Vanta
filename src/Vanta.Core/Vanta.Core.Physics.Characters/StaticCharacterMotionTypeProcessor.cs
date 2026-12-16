using BepuPhysics.Constraints;

namespace Vanta.Core.Physics.Characters;

public class StaticCharacterMotionTypeProcessor : OneBodyTypeProcessor<StaticCharacterMotionPrestep, CharacterMotionAccumulatedImpulse, StaticCharacterMotionFunctions, AccessAll, AccessAll>
{
	public const int BatchTypeId = 50;
}
