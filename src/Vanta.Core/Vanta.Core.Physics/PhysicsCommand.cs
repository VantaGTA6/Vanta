namespace Vanta.Core.Physics;

public struct PhysicsCommand(PhysicsCommandType type, object target, params object[] args)
{
	public PhysicsCommandType Type = type;

	public object Target = target;

	public object[] Args = args;
}
