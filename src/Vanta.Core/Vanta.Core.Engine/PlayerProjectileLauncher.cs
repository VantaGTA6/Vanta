using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;

namespace Vanta.Core.Engine;

public class PlayerProjectileLauncher : PlayerTool
{
	private Random Random;

	private HashSet<Entity> Entities = new HashSet<Entity>();

	private List<Entity> RemoveEntities = new List<Entity>();

	public PlayerProjectileLauncher(Player player)
		: base("ProjectileLauncher", "Projectile Launcher", "Launch a randomly shaped projectile", null, null)
	{
		Player = player;
		Random = new Random();
		CanUseInEditorMode = false;
		IconTexture = Player.GetHotbarIcon("HotbarHotdog");
	}

	public void FireProjectile()
	{
		float num = 1f;
		Piece piece = null;
		Mesh mesh = null;
		int num2 = Random.Next(15);
		if (num2 == 13 || Player.Input.IsButtonPressed("MoveSlow"))
		{
			float scale = Random.NextFloat(0.9f, 1.2f) * num;
			piece = Geometry.Instantiate("Hotdog", 1f, scale);
		}
		else
		{
			switch (num2)
			{
			case 0:
			{
				float radius2 = Random.NextFloat(0.025f, 0.15f) * num;
				mesh = Shape.CreateSphere(4, invert: false, radius2, uint.MaxValue, 1f);
				break;
			}
			case 1:
			{
				float radius = Random.NextFloat(0.025f, 0.15f) * num;
				float length = Random.NextFloat(0.05f, 0.3f) * num;
				mesh = Shape.CreateCapsule(4, invert: false, radius, length, recenter: true, uint.MaxValue, null, 1f);
				break;
			}
			case 2:
			{
				float radius3 = Random.NextFloat(0.025f, 0.15f) * num;
				float height = Random.NextFloat(0.05f, 0.3f) * num;
				mesh = Shape.CreateCylinder(4, invert: false, radius3, height, recenter: true, uint.MaxValue, null, 1f);
				break;
			}
			case 3:
			{
				float scale2 = Random.NextFloat(0.6f, 1f);
				piece = Geometry.Instantiate("Teapot", 1f, scale2);
				mesh = piece?.GetFirstMesh();
				break;
			}
			default:
			{
				float x = Random.NextFloat(0.05f, 0.3f) * num;
				float y = Random.NextFloat(0.05f, 0.3f) * num;
				float z = Random.NextFloat(0.05f, 0.3f) * num;
				mesh = Shape.CreateBox(new Vector3(x, y, z), uint.MaxValue, 1f);
				break;
			}
			}
		}
		if (mesh != null)
		{
			float num3 = Random.NextFloat(0f, 1f);
			float green = Random.NextFloat(0f, 1f);
			Texture attrs = Texture.CreateOnePx(new Colour(1f - num3, green, 1f, 1f));
			Texture albedo = null;
			if (Random.Next(10) == 0)
			{
				albedo = Texture.CreateOnePx(Random.NextColour());
			}
			mesh.SetDefaultTextures(albedo, null, attrs);
			if (piece == null)
			{
				piece = new Piece(mesh);
			}
		}
		if (piece != null)
		{
			Vector3 vector = Player.Character?.Velocity ?? Vector3.Zero;
			Vector3 viewDirection = Player.Camera.ViewDirection;
			float num4 = 1f * num;
			float num5 = 10f;
			float num6 = 10f;
			Entity entity = new Entity(piece, Player.Position + viewDirection * num4, Random.NextQuaternion());
			entity.EditorGroup = "Projectiles";
			entity.PhysicsType = PhysicsObjectType.Dynamic;
			entity.Velocity = vector + viewDirection * num5;
			entity.AngularVelocity = Random.NextVector3(-Vector3.One, Vector3.One) * num6;
			entity.Piece.Collider.BodyFriction = 3f;
			entity.Piece.Collider.SpeculativeMargin = 20f;
			Player.Level?.Add(entity, temp: true);
			Entities.Add(entity);
		}
	}

	public override void Unequip()
	{
	}

	public override void Use(int type)
	{
		if (type == 0)
		{
			FireProjectile();
		}
	}

	public override void Stop(int type)
	{
	}

	public override void Update(float elapsed)
	{
		Vector3 position = Player.Position;
		foreach (Entity entity in Entities)
		{
			if ((entity.Position - position).Length() > 100f)
			{
				RemoveEntities.Add(entity);
			}
		}
		foreach (Entity removeEntity in RemoveEntities)
		{
			Entities.Remove(removeEntity);
			Player.Level?.Remove(removeEntity);
		}
		RemoveEntities.Clear();
	}
}
