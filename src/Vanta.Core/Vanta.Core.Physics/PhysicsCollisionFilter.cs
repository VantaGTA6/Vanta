using System.Runtime.CompilerServices;

namespace Vanta.Core.Physics;

public struct PhysicsCollisionFilter
{
	public ulong SubgroupMembership;

	public ulong CollidableSubgroups;

	public int GroupId;

	public PhysicsCollisionFilter(int groupId)
	{
		GroupId = groupId;
		SubgroupMembership = ulong.MaxValue;
		CollidableSubgroups = ulong.MaxValue;
	}

	public PhysicsCollisionFilter(int groupId, int subgroupId)
	{
		GroupId = groupId;
		SubgroupMembership = (ulong)(1L << subgroupId);
		CollidableSubgroups = ulong.MaxValue;
	}

	public PhysicsCollisionFilter(int groupId, ulong subgroupMembership, ulong collidableSubgroups)
	{
		GroupId = groupId;
		SubgroupMembership = subgroupMembership;
		CollidableSubgroups = collidableSubgroups;
	}

	public void DisableCollision(int subgroupId)
	{
		CollidableSubgroups ^= (ulong)(1L << subgroupId);
	}

	public static void DisableCollision(ref PhysicsCollisionFilter filterA, ref PhysicsCollisionFilter filterB)
	{
		filterA.CollidableSubgroups &= ~filterB.SubgroupMembership;
		filterB.CollidableSubgroups &= ~filterA.SubgroupMembership;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool AllowCollision(in PhysicsCollisionFilter a, in PhysicsCollisionFilter b)
	{
		if (a.GroupId == b.GroupId)
		{
			return (a.CollidableSubgroups & b.SubgroupMembership) != 0;
		}
		return true;
	}
}
