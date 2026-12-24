using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Rendering;

namespace Vanta.Core.Engine;

public class Level : Entity
{
	public Scene Scene;

	public bool Pinned;

	public LevelsCollection Levels = new LevelsCollection();

	public List<Entity> Entities = new List<Entity>();

	public HashSet<Entity> TempEntities;

	public HashSet<Entity> AnimEntities;

	public HashSet<Entity> LightEntities;

	public List<Entity> Helpers;

	public BoundingBox StreamingBox;

	public bool BoundsDirty;

	public float MetersPerUnit = 1f;

	public float UnitsPerMeter = 1f;

	public bool Use64bitCoords;

	public bool RenderFurthestFirst;

	public bool IsLoading;

	public Action<float> UpdateAction;

	public Vector3 DefaultSpawnPoint = Vector3.Zero;

	public float TimeOfDay;

	public int TimeOfDayHour;

	public int TimeOfDayMinute;

	public Weather Weather;

	public Water Water;

	public LevelPhysics PhysicsSim;

	public LevelRender RenderData;

	public BackgroundBox Background;

	public bool InBackground;

	public Level BackgroundLevel;

	public HashSet<Entity> BackgroundLocals;

	public bool UseSubProjection;

	public virtual bool IsEmpty
	{
		get
		{
			if (Levels.Count == 0 && Entities.Count == 0)
			{
				if (TempEntities != null)
				{
					return TempEntities.Count == 0;
				}
				return true;
			}
			return false;
		}
	}

	public Level(string name = "", float metersPerUnit = 1f, bool use64bitCoords = false)
	{
		Name = name;
		MetersPerUnit = metersPerUnit;
		UnitsPerMeter = 1f / metersPerUnit;
		Use64bitCoords = use64bitCoords;
	}

	public void Dispose()
	{
		if (!Pinned)
		{
			Levels.Dispose();
			DisposePhysicsSim();
			DisposeBackground();
			RenderData?.Dispose();
		}
	}

	public virtual void Clear()
	{
		Levels.ClearLevels();
		Entities.Clear();
		TempEntities?.Clear();
		AnimEntities?.Clear();
		Helpers?.Clear();
		BackgroundLocals?.Clear();
	}

	public virtual void Add(Entity e, bool temp = false)
	{
		if (e == null)
		{
			return;
		}
		Level level = e.Level;
		e.Level = this;
		if (temp)
		{
			if (TempEntities == null)
			{
				TempEntities = new HashSet<Entity>();
			}
			TempEntities.Add(e);
		}
		else
		{
			Entities.Add(e);
		}
		if (e.Animator != null)
		{
			if (AnimEntities == null)
			{
				AnimEntities = new HashSet<Entity>();
			}
			AnimEntities.Add(e);
		}
		if (e.Lights != null)
		{
			if (LightEntities == null)
			{
				LightEntities = new HashSet<Entity>();
			}
			LightEntities.Add(e);
		}
		if (e is Level l)
		{
			AddLevel(l);
		}
		if (PhysicsSim != null)
		{
			PhysicsSim.Add(e);
		}
		BoundsDirty = true;
		e.OnLevelChanged(level);
	}

	public virtual void Remove(Entity e)
	{
		if (e != null)
		{
			if (TempEntities == null || !TempEntities.Remove(e))
			{
				Entities.Remove(e);
			}
			if (AnimEntities != null)
			{
				AnimEntities.Remove(e);
			}
			if (LightEntities != null)
			{
				LightEntities.Remove(e);
			}
			if (e is Level l)
			{
				RemoveLevel(l);
			}
			if (PhysicsSim != null)
			{
				PhysicsSim.Remove(e);
			}
			BoundsDirty = true;
		}
	}

	public void AddLevel(Level l)
	{
		if (l != null)
		{
			if (Scene != null)
			{
				l.SetScene(Scene);
			}
			Levels.AddLevel(l);
		}
	}

	public void RemoveLevel(Level l)
	{
		if (l != null)
		{
			Levels.RemoveLevel(l);
		}
	}

	public void AddRemLevels(IEnumerable<Level> add, IEnumerable<Level> rem)
	{
		if (add != null && Scene != null)
		{
			foreach (Level item in add)
			{
				item?.SetScene(Scene);
			}
		}
		Levels.AddRemLevels(add, rem);
	}

	public void AddHelper(Entity e)
	{
		if (e != null)
		{
			Level level = e.Level;
			e.Level = this;
			if (Helpers == null)
			{
				Helpers = new List<Entity>();
			}
			Helpers.Add(e);
			e.OnLevelChanged(level);
		}
	}

	public void RemoveHelper(Entity e)
	{
		if (e != null && Helpers != null)
		{
			Helpers.Remove(e);
		}
	}

	public Entity FindHelper(uint type)
	{
		if (Helpers == null)
		{
			return null;
		}
		for (int i = 0; i < Helpers.Count; i++)
		{
			Entity entity = Helpers[i];
			if (entity != null && (uint)entity.HelperType == type)
			{
				return entity;
			}
		}
		return null;
	}

	public virtual void Update(float elapsed)
	{
		UpdateTimeOfDay();
		UpdateBackground();
		if (BoundsDirty)
		{
			UpdateBounds();
			BoundsDirty = false;
		}
		if (UpdateAction != null)
		{
			UpdateAction(elapsed);
		}
		if (AnimEntities != null)
		{
			foreach (Entity animEntity in AnimEntities)
			{
				animEntity.Animator?.Update(elapsed);
			}
		}
		if (Water != null)
		{
			Water.Update(elapsed);
		}
		if (PhysicsSim != null)
		{
			PhysicsSim.Update(elapsed);
		}
		Levels.Update(elapsed);
		PropagateInBackground();
	}

	public virtual void UpdateRenderData()
	{
		RenderData?.Update();
	}

	public virtual void PreRender()
	{
		RenderData?.PreRender();
	}

	public virtual void ContentThreadProc()
	{
		Levels.ContentThread();
	}

	public virtual void GetAllLevels(List<Level> levels)
	{
		levels.Add(this);
		Levels.GetAllLevels(levels);
	}

	public virtual void GetSceneViews(List<SceneView> views)
	{
		bool flag = Renderer.EnableShadows.GetBool();
		if (LightEntities != null)
		{
			foreach (Entity lightEntity in LightEntities)
			{
				if (lightEntity == null || lightEntity.Lights == null)
				{
					continue;
				}
				for (int i = 0; i < lightEntity.Lights.Length; i++)
				{
					Light light = lightEntity.Lights[i];
					if (light != null && (flag || light.Params.Type == LightType.Ambient))
					{
						light.EnsureSceneView(Scene, this);
						if (light.SceneView != null && !light.Params.Disabled)
						{
							views.Add(light.SceneView);
						}
					}
				}
			}
		}
		Background?.GetSceneView(views);
	}

	public virtual void GetEntities(SceneViewProjection proj)
	{
		proj.Clear();
		if (proj.View.ViewEntities != null)
		{
			if (RenderData != null)
			{
				RenderData.GetEntities(proj);
			}
			else
			{
				proj.Entities.AddRange(proj.View.ViewEntities);
			}
		}
		else if (RenderData != null)
		{
			Background?.GetEntities(proj);
			RenderData.GetEntities(proj);
		}
		else
		{
			Background?.GetEntities(proj);
			for (int i = 0; i < Entities.Count; i++)
			{
				proj.CullOrAddEntity(Entities[i]);
			}
			GetTempEntities(proj);
		}
		proj.SortEntities(RenderFurthestFirst);
	}

	public virtual void GetEntities(BoundingBox box, List<Entity> entities)
	{
		for (int i = 0; i < Entities.Count; i++)
		{
			Entity entity = Entities[i];
			if (box.Contains(ref entity.BoundingBox) != ContainmentType.Disjoint)
			{
				entities.Add(entity);
			}
		}
		GetTempEntities(box, entities);
	}

	public virtual void GetHelpers(uint modeHash, List<Entity> helpers)
	{
		if (modeHash == 0 || modeHash == 236172790 || modeHash == 950613734)
		{
			return;
		}
		for (int i = 0; i < Entities.Count; i++)
		{
			Entity entity = Entities[i];
			if (entity.Piece != null)
			{
				helpers.Add(entity);
			}
		}
		if (TempEntities != null)
		{
			foreach (Entity tempEntity in TempEntities)
			{
				if (tempEntity.Piece != null)
				{
					helpers.Add(tempEntity);
				}
			}
		}
		if (Helpers == null)
		{
			return;
		}
		for (int j = 0; j < Helpers.Count; j++)
		{
			Entity entity2 = Helpers[j];
			if (entity2.Piece != null && ((uint)entity2.HelperType == 0 || (uint)entity2.HelperType == modeHash))
			{
				helpers.Add(entity2);
			}
		}
	}

	public virtual void GetAssets(uint typeHash, List<Asset> assets)
	{
		assets.AddRange(Asset.BaseAssets);
	}

	/// <summary>Searches the models of a level that has too many to list; null when <see cref="GetAssets"/> has them all.</summary>
	public virtual List<Asset> FindAssets(string query, int limit, out int total)
	{
		total = 0;
		return null;
	}

	public virtual void GetMaterials(uint typeHash, List<Material> materials)
	{
		materials.AddRange(Material.BaseMaterials);
	}

	/// <summary>Selects the object a simplified model stands for (<see cref="DistantModel.OneObject"/>), once it is loaded.</summary>
	public virtual void SelectDetail(Vanta.Core.Editor.EditorScene editor, Entity distant, bool add)
	{
	}

	public virtual string[] GetSelectionModes()
	{
		return null;
	}

	public override void UpdateBounds()
	{
		Vector3 vector = new Vector3(float.MaxValue);
		Vector3 vector2 = new Vector3(float.MinValue);
		Vector3 vector3 = new Vector3(float.MaxValue);
		Vector3 vector4 = new Vector3(float.MinValue);
		if (Piece != null)
		{
			vector = Piece.BoundingBox.Minimum;
			vector2 = Piece.BoundingBox.Maximum;
			vector3 = Piece.BoundingBox.Minimum - new Vector3(LodDistMax);
			vector4 = Piece.BoundingBox.Maximum + new Vector3(LodDistMax);
		}
		foreach (Entity entity in Entities)
		{
			vector = Vector3.Min(vector, entity.BoundingBox.Minimum);
			vector2 = Vector3.Max(vector2, entity.BoundingBox.Maximum);
			vector3 = Vector3.Min(vector3, entity.BoundingBox.Minimum - new Vector3(entity.LodDistMax));
			vector4 = Vector3.Max(vector4, entity.BoundingBox.Maximum + new Vector3(entity.LodDistMax));
		}
		BoundingSphere = new BoundingSphere((vector + vector2) * 0.5f, (vector2 - vector).Length() * 0.5f);
		BoundingBox = new BoundingBox(vector, vector2);
		StreamingBox = new BoundingBox(vector3, vector4);
	}

	public void SetScene(Scene s)
	{
		Scene = s;
		Levels.ForEach((Level l) =>
		{
			l.SetScene(s);
		});
	}

	public void GetTempEntities(SceneViewProjection proj)
	{
		if (TempEntities == null)
		{
			return;
		}
		foreach (Entity tempEntity in TempEntities)
		{
			proj.CullOrAddEntity(tempEntity);
		}
	}

	public void GetTempEntities(BoundingBox box, List<Entity> entities)
	{
		if (TempEntities == null)
		{
			return;
		}
		foreach (Entity tempEntity in TempEntities)
		{
			if (box.Contains(ref tempEntity.BoundingBox) != ContainmentType.Disjoint)
			{
				entities.Add(tempEntity);
			}
		}
	}

	public void InitRenderData()
	{
		if (RenderData == null)
		{
			RenderData = new LevelRender(this);
		}
	}

	public void InitPhysicsSim()
	{
		if (PhysicsSim == null)
		{
			PhysicsSim = new LevelPhysics(this);
		}
	}

	public void DisposePhysicsSim()
	{
		if (PhysicsSim != null)
		{
			PhysicsSim.Dispose();
			PhysicsSim = null;
		}
	}

	public virtual void UpdateTimeOfDay()
	{
		if (Scene != null)
		{
			Weather = Scene.Weather;
			TimeOfDay = Scene.TimeOfDay;
			TimeOfDayHour = (int)TimeOfDay % 24;
			TimeOfDayMinute = (int)(FloatUtil.Frac(TimeOfDay) * 60f);
		}
	}

	public void InitBackground(float size)
	{
		if (Background == null)
		{
			Background = new BackgroundBox(this, size);
		}
	}

	public void DisposeBackground()
	{
		Background = null;
	}

	public void UpdateBackground()
	{
		InBackground = false;
		if (Background == null)
		{
			return;
		}
		Background.Update();
		if (Level != null)
		{
			Level.EnsureBackgroundLocals(this);
			if (Background.IsActive)
			{
				Level.InBackground = true;
			}
		}
	}

	public void PropagateInBackground()
	{
		if (Level != null && InBackground)
		{
			Level.InBackground = true;
		}
	}

	public virtual void EnsureBackgroundLocals(Level childLevel)
	{
	}

	public override BaseCreateType[] GetCreateTypes()
	{
		return new BaseCreateType[1] { BaseCreateType.Entity };
	}

	public override BaseObject CreateObject(in BaseCreateArgs args)
	{
		if (args.Type.Name == "Entity")
		{
			Piece piece = Asset.GetBaseAsset(args.AssetName)?.Piece;
			if (piece == null)
			{
				return null;
			}
			Entity entity = new Entity(piece, in args.Transform);
			InsertObject(entity);
			return entity;
		}
		return null;
	}

	public override void InsertObject(BaseObject obj)
	{
		if (obj is Entity e)
		{
			Add(e);
		}
	}

	public override void DeleteObject(BaseObject obj)
	{
		if (obj is Entity e)
		{
			Remove(e);
		}
	}

	public override void PreSaveUpdate()
	{
		for (int i = 0; i < Entities.Count; i++)
		{
			Entities[i]?.PreSaveUpdate();
		}
	}

	public bool IsChildOf(Level parent)
	{
		for (Level level = Level; level != null; level = level.Level)
		{
			if (level == parent)
			{
				return true;
			}
		}
		return false;
	}

	public Level GetChildLevel(Level target)
	{
		for (Level level = target; level != null; level = level.Level)
		{
			if (level.Level == this)
			{
				return level;
			}
		}
		return null;
	}

	public Level GetCommonParent(Level target)
	{
		if (target == null)
		{
			return null;
		}
		Level level = Level;
		if (level == null)
		{
			return null;
		}
		while (level != null)
		{
			for (Level level2 = target.Level; level2 != null; level2 = level2.Level)
			{
				if (level2 == level)
				{
					return level;
				}
			}
			level = level.Level;
		}
		return null;
	}

	public Vector3 TransformTo(in Vector3 p, Level target)
	{
		if (target == null)
		{
			return p;
		}
		if (target == this)
		{
			return p;
		}
		return TransformTo(new Vector3D(in p), target).ToVector3();
	}

	public Vector3D TransformTo(in Vector3L p, Level target)
	{
		if (target == null)
		{
			return p.ToVector3D();
		}
		if (target == this)
		{
			return p.ToVector3D();
		}
		return TransformTo(p.ToVector3D(), target);
	}

	public Vector3D TransformTo(in Vector3D p, Level target)
	{
		if (target == null)
		{
			return p;
		}
		if (target == this)
		{
			return p;
		}
		Level level = this;
		Vector3D p2 = p;
		if (IsChildOf(target))
		{
			while (level != null && level != target)
			{
				p2 = level.TransformToParent(in p2);
				level = level.Level;
			}
		}
		else if (target.IsChildOf(this))
		{
			while (level != null && level != target)
			{
				Level childLevel = level.GetChildLevel(target);
				p2 = level.TransformToChild(in p2, childLevel);
				level = childLevel;
			}
		}
		else
		{
			Level commonParent = GetCommonParent(target);
			if (commonParent == null)
			{
				return p2;
			}
			while (level != null && level != commonParent)
			{
				p2 = level.TransformToParent(in p2);
				level = level.Level;
			}
			if (level != commonParent)
			{
				return p2;
			}
			while (level != null && level != target)
			{
				Level childLevel2 = level.GetChildLevel(target);
				p2 = level.TransformToChild(in p2, childLevel2);
				level = childLevel2;
			}
		}
		return p2;
	}

	public Vector3D TransformToParent(in Vector3D p)
	{
		if (Level == null)
		{
			return p;
		}
		double num = MetersPerUnit * Level.UnitsPerMeter;
		return (Level.Use64bitCoords ? Position64.ToVector3D() : new Vector3D(Position)) + Orientation.Multiply(p * num);
	}

	public Vector3L TransformToParent64(in Vector3L p)
	{
		if (Level == null)
		{
			return p;
		}
		double scale = MetersPerUnit * Level.UnitsPerMeter;
		Vector3D b = p.RelativeTo(in Vector3L.Zero, scale);
		return Position64 + new Vector3L(Orientation.Multiply(in b));
	}

	public Vector3D TransformToChild(in Vector3D p, Level c)
	{
		if (c == null)
		{
			return p;
		}
		double num = MetersPerUnit * c.UnitsPerMeter;
		Vector3D b = (Use64bitCoords ? c.Position64.ToVector3D() : new Vector3D(c.Position));
		return c.OrientationInv.Multiply((p - b) * num);
	}

	public Vector3L TransformToChild64(in Vector3L p, Level c)
	{
		if (c == null)
		{
			return p;
		}
		double scale = MetersPerUnit * c.UnitsPerMeter;
		Vector3D b = p.RelativeTo(in c.Position64, scale);
		return new Vector3L(c.OrientationInv.Multiply(in b));
	}

	public Vector3L TransformToParent64(in Vector3 p)
	{
		if (Level == null)
		{
			return Vector3L.Zero;
		}
		double num = MetersPerUnit * Level.UnitsPerMeter;
		Vector3D b = new Vector3D(in p) * num;
		return Position64 + new Vector3L(Orientation.Multiply(in b));
	}

	public Vector3 TransformFromParent64(in Vector3L p)
	{
		if (Level == null)
		{
			return Vector3.Zero;
		}
		double scale = Level.MetersPerUnit * UnitsPerMeter;
		return OrientationInv.Multiply(p.RelativeTo(in Position64, scale)).ToVector3();
	}

	public void TransformToParent(Entity e)
	{
		if (e != null && Level != null)
		{
			double num = MetersPerUnit * Level.UnitsPerMeter;
			Quaternion orientation = Quaternion.Normalize(Orientation * e.Orientation);
			e.Velocity = (Orientation.Multiply(new Vector3D(in e.Velocity)) * num + new Vector3D(in Velocity)).ToVector3();
			e.AngularVelocity = Orientation.Multiply(in e.AngularVelocity);
			if (Use64bitCoords)
			{
				Vector3D b = e.Position64.RelativeTo(in Vector3L.Zero, num);
				e.Position64 = Position64 + new Vector3L(Orientation.Multiply(in b));
				e.SetOrientation(in orientation, updateBounds: false);
			}
			else if (Level.Use64bitCoords)
			{
				Vector3D b2 = new Vector3D(e.Position) * num;
				e.Position64 = Position64 + new Vector3L(Orientation.Multiply(in b2));
				e.SetTransform(Vector3.Zero, in orientation);
			}
			else
			{
				e.SetTransform(Orientation.Multiply(e.Position) + Position, in orientation);
			}
		}
	}

	public void TransformToChild(Entity e, Level c, double maxvel = 0.0, double maxvelmult = 0.0)
	{
		double num = MetersPerUnit * c.UnitsPerMeter;
		Quaternion orientation = Quaternion.Normalize(c.OrientationInv * e.Orientation);
		Vector3 angularVelocity = c.OrientationInv.Multiply(in e.AngularVelocity);
		Vector3D v = c.OrientationInv.Multiply(new Vector3D(e.Velocity - c.Velocity)) * num;
		double num2 = Vector3D.Length(in v);
		if (!double.IsFinite(num2))
		{
			v = Vector3D.Zero;
		}
		else if (maxvel != 0.0 && num2 > maxvel)
		{
			v *= maxvelmult;
		}
		e.Velocity = v.ToVector3();
		e.AngularVelocity = angularVelocity;
		if (Use64bitCoords)
		{
			Vector3D b = e.Position64.RelativeTo(in c.Position64, num);
			if (c.Use64bitCoords)
			{
				e.Position64 = new Vector3L(c.OrientationInv.Multiply(in b));
				e.SetTransform(Vector3.Zero, in orientation);
			}
			else
			{
				Vector3 position = c.OrientationInv.Multiply(in b).ToVector3();
				e.Position64 = Vector3L.Zero;
				e.SetTransform(in position, in orientation);
			}
		}
		else
		{
			e.SetTransform(c.OrientationInv.Multiply(e.Position - c.Position), in orientation);
		}
	}

	public override string ToString()
	{
		return "Level: " + base.ToString();
	}
}
