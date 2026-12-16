namespace Vanta.Core.Physics;

public struct PhysicsObjectConfig(in PhysicsObjectRef o, PhysicsObjectType type)
{
	public PhysicsObjectRef Object = o;

	public PhysicsObjectType Type = type;

	public PhysicsObjectState InitialState = default;

	public PhysicsObjectConfig[] Children = null;

	public Collider Collider = o.Collider;

	public int Handle = 0;

	public int[] Constraints = null;
}
