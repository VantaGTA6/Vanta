using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;

namespace Vanta.Core.Engine;

public class SceneViewProjection
{
	public SceneView View;

	public SceneViewProjectionParams Params;

	public SceneViewProjection ParentProjection;

	public SceneViewProjection ChildProjection;

	public Level Level;

	public Frustum Frustum = new Frustum();

	public List<(int, int)> EntityInds = new List<(int, int)>();

	public List<int> LightInds = new List<int>();

	public List<Entity> Entities = new List<Entity>();

	public List<Entity> Lights = new List<Entity>();

	public float MinEntitySize;

	public bool IsSubProjection;

	public SceneViewProjection(SceneView view)
	{
		View = view;
	}

	public void Clear()
	{
		EntityInds.Clear();
		LightInds.Clear();
		Entities.Clear();
		Lights.Clear();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 GetEntityCameraRelative(Entity entity)
	{
		if (!Level.Use64bitCoords)
		{
			return entity.Position - Params.Position;
		}
		if (!IsSubProjection)
		{
			return (entity.Position64 - Params.Position64).ToVector3();
		}
		return (entity.Position64.ToVector3D() - new Vector3D(in Params.Position)).ToVector3();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool IsEntityVisible(Entity entity, float minsize = 0f)
	{
		if (!entity.Enabled)
		{
			return false;
		}
		if (entity.BoundingSphere.Radius < MinEntitySize)
		{
			return false;
		}
		if (entity.UseBoundingSphere)
		{
			float radius = entity.BoundingSphere.Radius;
			Vector3 c = GetEntityCameraRelative(entity);
			float num = entity.CurrentDistance;
			if (num == 0f)
			{
				num = c.Length();
			}
			if (num <= 0f)
			{
				num = 0.1f;
			}
			if (radius / num <= minsize)
			{
				return false;
			}
			if (!Frustum.ContainsSphereNoOpt(ref c, radius))
			{
				return false;
			}
		}
		else
		{
			if (entity.BoundingBox.Minimum == entity.BoundingBox.Maximum)
			{
				return false;
			}
			if (!Frustum.ContainsAABB(ref entity.BoundingBox))
			{
				return false;
			}
		}
		if (View.Type == SceneViewType.Screen && !IsSubProjection && IsOccluded(entity))
		{
			Vanta.Core.Rendering.OcclusionCulling.CountOccluded();
			return Vanta.Core.Rendering.OcclusionCulling.DebugCountOnly.GetBool();
		}
		return true;
	}

	private bool IsOccluded(Entity entity)
	{
		var occlusion = System.Threading.Volatile.Read(ref View.Occlusion);
		if (occlusion == null || Level is not StreamingLevelBase || Level.Use64bitCoords
			|| !Vanta.Core.Rendering.OcclusionCulling.Enabled.GetBool()
			|| Vector3.DistanceSquared(Params.Position, occlusion.Position) > Vanta.Core.Rendering.OcclusionCulling.Snapshot.MaxCameraTravel * Vanta.Core.Rendering.OcclusionCulling.Snapshot.MaxCameraTravel)
			return false;
		// Union of the box and the sphere: either alone may be stale for some entity kinds.
		var sphere = entity.BoundingSphere;
		var min = Vector3.Min(entity.BoundingBox.Minimum, sphere.Center - new Vector3(sphere.Radius));
		var max = Vector3.Max(entity.BoundingBox.Maximum, sphere.Center + new Vector3(sphere.Radius));
		if (!float.IsFinite(min.X + min.Y + min.Z + max.X + max.Y + max.Z))
			return false;
		Vanta.Core.Rendering.OcclusionCulling.CountTested();
		return occlusion.IsOccluded(min - occlusion.Position, max - occlusion.Position);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void CullOrAddEntity(Entity entity, int index = -1, float minsize = 0f)
	{
		if (!entity.Enabled || entity.BoundingSphere.Radius < MinEntitySize)
		{
			return;
		}
		if (View.Type == SceneViewType.Screen)
		{
			entity.CurrentDistance = entity.Batch is { UseBoxForLodDistance: true } batch
				? Vector3.Distance(Params.Position, Vector3.Clamp(Params.Position, batch.Box.Minimum, batch.Box.Maximum))
				: GetEntityCameraRelative(entity).Length();
		}
		if (entity.Lights != null && View.Type != SceneViewType.ShadowMap)
		{
			BoundingBox box = entity.LightsBox.Transform(in entity.WorldTransform);
			if (Frustum.ContainsAABB(ref box))
			{
				if (index < 0)
				{
					Lights.Add(entity);
				}
				else
				{
					LightInds.Add(index);
				}
			}
		}
		if (entity.Piece == null || !IsEntityVisible(entity, minsize))
		{
			return;
		}
		if (index < 0)
		{
			Entities.Add(entity);
			return;
		}
		int lodLevel = entity.GetLodLevel(View.Type == SceneViewType.ShadowMap);
		if (lodLevel >= 0)
		{
			EntityInds.Add((index, lodLevel));
		}
	}

	public void SortEntities(bool furthestFirst = false)
	{
		if (View.Params.Type == SceneViewType.ShadowMap)
		{
			return;
		}
		if (furthestFirst)
		{
			Entities.Sort((Entity a, Entity b) => b.CurrentDistance.CompareTo(a.CurrentDistance));
		}
		else
		{
			Entities.Sort((Entity a, Entity b) => a.CurrentDistance.CompareTo(b.CurrentDistance));
		}
	}

	public Ray Unproject(int x, int y)
	{
		float fx = (float)x / (float)View.Params.Width * 2f - 1f;
		float fy = (float)y / (float)View.Params.Height * -2f + 1f;
		return Unproject(fx, fy);
	}

	public Ray Unproject(float fx, float fy)
	{
		Ray result = default;
		Vector3 vector = Params.ViewProjInvMatrix.MultiplyW(new Vector3(fx, fy, 1f));
		Vector3 vector2 = Params.ViewProjInvMatrix.MultiplyW(new Vector3(fx, fy, 0f));
		result.Direction = Vector3.Normalize(vector2 - vector);
		result.Position = Frustum.Position;
		return result;
	}

	public Ray GetMouseRay(InputManager input)
	{
		if (!input.MouseCursorVisible)
		{
			return Unproject(0f, 0f);
		}
		return Unproject(input.MouseX, input.MouseY);
	}

	public Ray GetForwardRay()
	{
		return Unproject(0f, 0f);
	}

	public void RayIntersect(SceneRayIntersection rayIntersection, bool dynamicOnly)
	{
		List<Entity> list = Level.RenderData?.Entities;
		if (list != null)
		{
			for (int i = 0; i < EntityInds.Count; i++)
			{
				int item = EntityInds[i].Item1;
				Entity entity = list[item];
				if (entity != null && !entity.DisableMouseSelect && (!dynamicOnly || entity.PhysicsType == PhysicsObjectType.Dynamic) && entity.RayIntersect(rayIntersection))
				{
					rayIntersection.CurrentHitProjection = this;
				}
			}
		}
		for (int j = 0; j < Entities.Count; j++)
		{
			Entity entity2 = Entities[j];
			if (!entity2.DisableMouseSelect && (!dynamicOnly || entity2.PhysicsType == PhysicsObjectType.Dynamic) && entity2.RayIntersect(rayIntersection))
			{
				rayIntersection.CurrentHitProjection = this;
			}
		}
	}

	public override string ToString()
	{
		return "SceneViewProjection : " + (Level?.ToString() ?? "No Level");
	}
}
