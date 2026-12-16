using BepuPhysics.Collidables;

namespace Vanta.Core.Physics;

public struct PhysicsCacheItem
{
	public TypedIndex Shape;

	public int RefCount;
}
