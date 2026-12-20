using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering;

namespace Vanta.Core.Engine;

public abstract class StreamingLevelBase : Level
{
	public bool StreamInitialised;

	public bool StreamInitSuccess;

	public volatile bool StreamUpdate;

	public volatile bool StreamUpdateRequest;

	public bool StreamPositionLock;

	public Vector3 StreamPosition;

	public Vector3L StreamPosition64;

	public StreamingSet<Entity> StreamEntities = new StreamingSet<Entity>();

	public StreamingSet<Light> StreamLights = new StreamingSet<Light>();

	public StreamingSet<Entity> StreamPhysics = new StreamingSet<Entity>();

	public StreamingSet<Entity> StreamNavmeshes = new StreamingSet<Entity>();

	public StreamingSet<Entity> StreamAnimations = new StreamingSet<Entity>();

	public StreamingSet<Entity> StreamHelpers = new StreamingSet<Entity>();

	public StreamingBVH StreamBVH;

	public EntityBVH StreamEntitiesBVH;

	public HashSet<Entity> StreamEntitiesExtra;

	public readonly LodFade.Tracker StreamFades = new LodFade.Tracker();

	public bool StreamAutoCleanupEnable = true;

	public bool StreamAutoUpdatePosition = true;

	public float StreamingUpdateDistance = 1f;

	public bool StreamTimeOfDayUpdate = true;

	private float StreamTimeOfDayPrev;

	public float StreamPhysicsRange = 200f;

	public float StreamNavmeshesRange = 200f;

	public ConcurrentQueue<Action> StreamInvokeActions = new ConcurrentQueue<Action>();

	public Statistic StreamEntityCountStat = Statistics.Register("Streaming.EntityCount", StatisticType.Counter);

	public Statistic StreamLightsCountStat = Statistics.Register("Streaming.LightsCount", StatisticType.Counter);

	public Statistic StreamPhysicsCountStat = Statistics.Register("Streaming.PhysicsCount", StatisticType.Counter);

	public Statistic StreamNavmeshesCountStat = Statistics.Register("Streaming.NavmeshesCount", StatisticType.Counter);

	public Statistic StreamAnimationsCountStat = Statistics.Register("Streaming.AnimationsCount", StatisticType.Counter);

	public Statistic StreamHelpersCountStat = Statistics.Register("Streaming.HelpersCount", StatisticType.Counter);

	public static Setting EnableStreamShadowmaps = Settings.Register("Streaming.EnableStreamShadowmaps", SettingType.Bool, true);

	public StreamingLevelBase(string name)
		: base(name)
	{
		IsLoading = true;
	}

	public void UpdateStreamingPosition(Vector3 pos)
	{
		if (!StreamPositionLock && !((pos - StreamPosition).Length() < StreamingUpdateDistance))
		{
			StreamPosition = pos;
			StreamUpdateRequest = true;
		}
	}

	public override void Update(float elapsed)
	{
		HashSet<Entity> activeSet = StreamAnimations.ActiveSet;
		if (activeSet.Count > 0)
		{
			foreach (Entity item in activeSet)
			{
				item.Animator?.Update(elapsed);
			}
		}
		base.Update(elapsed);
	}

	public override void PreRender()
	{
		base.PreRender();
		if (StreamUpdateRequest)
		{
			StreamUpdateRequest = false;
			StreamUpdate = true;
		}
	}

	public override void ContentThreadProc()
	{
		if (!StreamInitialised)
		{
			StreamInitialised = true;
			UpdateTimeOfDay();
			if (!StreamingInit())
			{
				return;
			}
			StreamUpdate = true;
			StreamInitSuccess = true;
		}
		if (StreamInitSuccess)
		{
			CheckNeedsStreamUpdate();
			if (!StreamUpdate)
			{
				base.ContentThreadProc();
				return;
			}
			StreamUpdate = false;
			GetCache()?.BeginFrame();
			StreamingPreUpdate();
			StreamingIterationBegin();
			StreamingUpdate();
			StreamingLightsUpdate();
			StreamingPhysicsUpdate();
			StreamingAnimationsUpdate();
			StreamingIterationEnd();
			IsLoading = false;
			base.ContentThreadProc();
		}
	}

	protected virtual void CheckNeedsStreamUpdate()
	{
		if (StreamTimeOfDayUpdate && TimeOfDay != StreamTimeOfDayPrev)
		{
			StreamTimeOfDayPrev = TimeOfDay;
			StreamUpdateRequest = true;
		}
	}

	protected virtual void StreamingPreUpdate()
	{
		if (StreamAutoCleanupEnable)
		{
			foreach (Entity item in StreamEntities.PreviousSet)
			{
				if (item.StreamAutoCleanup && !StreamEntities.ActiveSet.Contains(item))
				{
					item.StreamingCleanup();
				}
			}
		}
		Action result;
		while (StreamInvokeActions.TryDequeue(out result))
		{
			result();
		}
	}

	protected virtual void StreamingIterationBegin()
	{
		StreamEntities.BeginIteration();
		StreamLights.BeginIteration();
		StreamPhysics.BeginIteration();
		StreamNavmeshes.BeginIteration();
		StreamAnimations.BeginIteration();
		StreamHelpers.BeginIteration();
		if (StreamEntitiesExtra == null)
		{
			return;
		}
		foreach (Entity item in StreamEntitiesExtra)
		{
			StreamEntities.CurrentSet.Add(item);
		}
	}

	protected virtual void StreamingIterationEnd()
	{
		StreamFades.Update(StreamEntities);
		RenderData?.StreamingUpdate();
		StreamEntities.EndIteration();
		StreamLights.EndIteration();
		StreamPhysics.EndIteration();
		StreamNavmeshes.EndIteration();
		StreamAnimations.EndIteration();
		StreamHelpers.EndIteration();
		StreamEntityCountStat.SetCounter(StreamEntities.CurrentSet.Count);
		StreamLightsCountStat.SetCounter(StreamLights.CurrentSet.Count);
		StreamPhysicsCountStat.SetCounter(StreamPhysics.CurrentSet.Count);
		StreamNavmeshesCountStat.SetCounter(StreamNavmeshes.CurrentSet.Count);
		StreamAnimationsCountStat.SetCounter(StreamAnimations.CurrentSet.Count);
		StreamHelpersCountStat.SetCounter(StreamHelpers.CurrentSet.Count);
	}

	protected virtual void StreamingLightsUpdate()
	{
		StreamEntitiesBVH = new EntityBVH(StreamEntities.CurrentSet.ToArray());
		if (!EnableStreamShadowmaps.GetBool() || !Renderer.EnableShadows.GetBool())
		{
			return;
		}
		foreach (Entity item in StreamEntities.CurrentSet)
		{
			Light[] lights = item.Lights;
			if (lights == null || item.StreamingDistance > 50f)
			{
				continue;
			}
			foreach (Light light in lights)
			{
				if (light == null || light.Params.Disabled)
				{
					continue;
				}
				light.EnsureSceneView(Scene, this);
				SceneView sceneView = light.SceneView;
				if (sceneView != null)
				{
					BoundingBox box = light.BoundingBox.Transform(in item.WorldTransform);
					HashSet<Entity> entitiesInBox = StreamEntitiesBVH.GetEntitiesInBox(box);
					if (light.DisableSelfShadow)
					{
						entitiesInBox.Remove(item);
					}
					sceneView.ViewEntities = entitiesInBox;
				}
				light.StreamStaticShadowmap = true;
				light.StreamUpdateShadowmap = true;
				StreamLights.Add(light);
			}
		}
	}

	protected virtual void StreamingPhysicsUpdate()
	{
		foreach (Entity item in StreamEntities.CurrentSet)
		{
			if (!(item.StreamingDistance > StreamPhysicsRange) && item.Batch == null)
			{
				Piece piece = item.Piece;
				if (piece != null && piece.Collider != null)
				{
					StreamPhysics.Add(item);
				}
			}
		}
		if (PhysicsSim == null)
		{
			return;
		}
		foreach (Entity item2 in StreamPhysics.PreviousSet)
		{
			if (!StreamPhysics.CurrentSet.Contains(item2))
			{
				PhysicsSim.Remove(item2);
			}
		}
		foreach (Entity item3 in StreamPhysics.CurrentSet)
		{
			if (!StreamPhysics.PreviousSet.Contains(item3))
			{
				PhysicsSim.Add(item3);
			}
		}
	}

	protected virtual void StreamingAnimationsUpdate()
	{
		foreach (Entity item in StreamEntities.CurrentSet)
		{
			if (item.Animator != null)
			{
				StreamAnimations.Add(item);
			}
		}
	}

	public override void GetSceneViews(List<SceneView> views)
	{
		base.GetSceneViews(views);
		SceneViewProjection sceneViewProjection = (Scene?.DefaultView)?.LocalProjection;
		if (sceneViewProjection == null)
		{
			return;
		}
		HashSet<Light> activeSet = StreamLights.ActiveSet;
		if (activeSet == null)
		{
			return;
		}
		foreach (Light item in activeSet)
		{
			if (item != null && item.SceneView != null && item.Entity != null)
			{
				BoundingBox box = item.BoundingBox.Transform(in item.Entity.WorldTransform);
				if (sceneViewProjection.Frustum.ContainsAABB(ref box) && (!item.StreamStaticShadowmap || item.StreamUpdateShadowmap))
				{
					item.StreamUpdateShadowmap = false;
					views.Add(item.SceneView);
				}
			}
		}
	}

	public override void GetEntities(SceneViewProjection proj)
	{
		proj.Clear();
		if (proj.View.ViewEntities != null)
		{
			if (RenderData == null)
			{
				foreach (Entity viewEntity in proj.View.ViewEntities)
				{
					proj.CullOrAddEntity(viewEntity);
				}
				return;
			}
			RenderData.GetEntities(proj);
		}
		else
		{
			Background?.GetEntities(proj);
			if (RenderData != null)
			{
				RenderData.GetEntities(proj);
			}
			else
			{
				GetTempEntities(proj);
			}
			if (StreamAutoUpdatePosition && proj.View.Type == SceneViewType.Screen)
			{
				UpdateStreamingPosition(proj.Params.Position);
			}
		}
	}

	public override void GetEntities(BoundingBox box, List<Entity> entities)
	{
		base.GetEntities(box, entities);
		foreach (Entity item in StreamEntities.ActiveSet)
		{
			if (box.Contains(ref item.BoundingBox) != ContainmentType.Disjoint)
			{
				entities.Add(item);
			}
		}
	}

	public override void GetHelpers(uint modeHash, List<Entity> helpers)
	{
		base.GetHelpers(modeHash, helpers);
		switch (modeHash)
		{
		case 0u:
		case 236172790u:
		case 950613734u:
			return;
		case 1053388389u:
			helpers.AddRange(StreamPhysics.ActiveSet);
			return;
		case 1482160697u:
			helpers.AddRange(StreamNavmeshes.ActiveSet);
			return;
		case 3888315107u:
			helpers.AddRange(StreamEntities.ActiveSet);
			return;
		}
		foreach (Entity item in StreamHelpers.ActiveSet)
		{
			if (item != null && ((uint)item.HelperType == 0 || (uint)item.HelperType == modeHash))
			{
				helpers.Add(item);
			}
		}
	}

	public abstract Game GetGame();

	public abstract StreamingCache GetCache();

	public abstract FileManager GetFileManager();

	protected abstract bool StreamingInit();

	protected abstract void StreamingUpdate();

	public void StreamInvoke(Action a)
	{
		if (a != null)
		{
			StreamInvokeActions.Enqueue(a);
			StreamUpdateRequest = true;
		}
	}

	public void AddStreamExtra(Entity ent)
	{
		if (StreamEntitiesExtra == null)
		{
			StreamEntitiesExtra = new HashSet<Entity>();
		}
		StreamEntitiesExtra.Add(ent);
	}

	public void RemoveStreamExtra(Entity ent)
	{
		StreamEntitiesExtra?.Remove(ent);
	}

	public virtual void UpdateProjectItem(ProjectItem item, ProjectItemAction action)
	{
		if (action == ProjectItemAction.LoadFile)
		{
			GetCache()?.Invalidate(item.GamePath);
			StreamUpdateRequest = true;
		}
		if (action == ProjectItemAction.UnloadFile)
		{
			GetCache()?.Invalidate(item.GamePath);
			StreamUpdateRequest = true;
		}
		if (action == ProjectItemAction.PinObject)
		{
			GetCache()?.SetPinned(item.GamePath, pinned: true);
		}
		if (action == ProjectItemAction.UnpinObject)
		{
			GetCache()?.SetPinned(item.GamePath, pinned: false);
		}
	}

	public override BaseCreateType[] GetCreateTypes()
	{
		return null;
	}
}
