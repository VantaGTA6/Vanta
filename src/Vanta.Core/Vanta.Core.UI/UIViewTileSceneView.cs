using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIViewTileSceneView : SceneView
{
	public UIViewTileScene TileScene;

	public Piece Piece;

	public Entity Entity;

	public float EntityRotation;

	public float ViewDistance = 2.6f;

	public Vector3 ViewRotation = new Vector3(0.6f, 0.35f, 0f);

	public UIViewTileSceneView(Piece p, int w, int h, float viewDist = 2.6f, float entityRot = 0f)
	{
		Vector3 position = new Vector3(0f, 0f, 0f);
		Quaternion orientation = QuaternionExt.LookAtLH(Vector3.Zero, Vector3.UnitY, Vector3.UnitZ);
		float num = viewDist;
		ViewDistance = viewDist;
		EntityRotation = entityRot;
		Piece = p;
		CreateEntity(initialLoad: true);
		if (Entity != null)
		{
			LocalProjection.Entities.Add(Entity);
			num = Entity.BoundingSphere.Radius * ViewDistance;
			position = Entity.BoundingSphere.Center;
		}
		CreateScene();
		Camera = new Camera();
		Camera.SetWindowSize(w, h);
		Camera.FollowEntity = new Entity();
		Camera.FollowEntity.Level = TileScene.Level;
		Camera.FollowEntity.Position = position;
		Camera.FollowEntity.Orientation = orientation;
		Camera.TargetDistance = num;
		Camera.CurrentDistance = num;
		Camera.TargetRotation = ViewRotation;
		Camera.CurrentRotation = Camera.TargetRotation;
		Camera.Update(100f);
		Params.Type = SceneViewType.Texture;
		Params.Shading = SceneViewShading.Forward;
		Params.LodLevel = 0;
		Params.Order = 1000;
		Params.Width = w;
		Params.Height = h;
		Params.SampleCount = -1;
		Params.SampleQuality = -1;
		LocalOnly = true;
		KeepWholePicture = true;
		LocalProjection.Level = TileScene.Level;
		Projections.Add(LocalProjection);
		Update();
	}

	public virtual void CreateScene()
	{
		TileScene = new UIViewTileScene("ViewTile");
		Scene = TileScene;
	}

	public virtual void Clear()
	{
		if (Entity != null)
		{
			Entity.Piece = null;
		}
		Entity = null;
		LocalProjection.Clear();
		RenderCompleted = false;
		Camera.TargetRotation = ViewRotation;
		Camera.CurrentRotation = Camera.TargetRotation;
	}

	public virtual void CreateEntity(bool initialLoad)
	{
		if (Piece != null)
		{
			Entity = new Entity(Piece);
			if (EntityRotation != 0f)
			{
				Entity.SetOrientation(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, EntityRotation));
			}
		}
	}

	public virtual void EnsureEntity()
	{
		if (Entity == null)
		{
			CreateEntity(initialLoad: false);
			LocalProjection.Clear();
			if (Entity != null)
			{
				LocalProjection.Entities.Add(Entity);
				float num = Entity.BoundingSphere.Radius * ViewDistance;
				Vector3 center = Entity.BoundingSphere.Center;
				Camera.FollowEntity.Position = center;
				Camera.TargetDistance = num;
				Camera.CurrentDistance = num;
				Camera.Update(100f);
				Update();
				RenderCompleted = false;
			}
		}
	}

	public void SetViewRotation(Vector3 rotation, bool update = true)
	{
		ViewRotation = rotation;
		Camera.TargetRotation = ViewRotation;
		Camera.CurrentRotation = Camera.TargetRotation;
		if (update)
		{
			Camera.Update(100f);
			Update();
		}
	}

	public void SetLightDirection(Vector3 dir)
	{
		Scene.DefaultDirectionalLight.Params.Direction = Vector3.Normalize(dir);
	}
}
