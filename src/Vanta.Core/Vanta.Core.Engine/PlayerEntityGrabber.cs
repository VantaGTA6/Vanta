using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;

namespace Vanta.Core.Engine;

public class PlayerEntityGrabber : PlayerTool
{
	public Entity Entity;

	private Vector3 GrabStartEntityPos;

	private Vector3 GrabStartHitPos;

	private float GrabStartDist;

	public PlayerEntityGrabber(Player player)
		: base("EntityGrabber", "Entity Grabber", "Grab a dynamic entity and drop it somewhere else", null, null)
	{
		Player = player;
	}

	public void Grab(SceneRayIntersection sri)
	{
		Grab(sri.CurrentHitEntity, sri.Ray, sri.CurrentHitDist);
	}

	public void Grab(Entity e, Ray r, float d)
	{
		if (e != null)
		{
			Entity = e;
			GrabStartEntityPos = e.Position;
			GrabStartHitPos = r.Position + r.Direction * d;
			GrabStartDist = d;
		}
	}

	public void Drop()
	{
		Entity = null;
	}

	public override void Unequip()
	{
	}

	public override void Use(int type)
	{
	}

	public override void Stop(int type)
	{
	}

	public override void Update(float elapsed)
	{
		if (Entity != null)
		{
			Ray aimingRay = Player.GetAimingRay();
			Vector3 vector = aimingRay.Position + aimingRay.Direction * GrabStartDist;
			Vector3 vector2 = GrabStartEntityPos + (vector - GrabStartHitPos);
			Vector3 velocity = (vector2 - Entity.Position) / elapsed;
			Entity.Position = vector2;
			Entity.Velocity = velocity;
			Entity.AngularVelocity = Vector3.Clamp(Entity.AngularVelocity, new Vector3(-10f), new Vector3(10f));
			Entity.UpdateBounds();
			Entity.PhysicsStartAsleep = false;
			Player.Level?.PhysicsSim?.SendCommand(PhysicsCommandType.UpdateEntity, Entity);
		}
	}
}
