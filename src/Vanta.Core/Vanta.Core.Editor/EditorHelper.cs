using Vanta.Core.Engine;
using Vanta.Core.Physics;

namespace Vanta.Core.Editor;

public class EditorHelper : Entity
{
	private bool BoundsUpdated;

	public Entity EditorEntity { get; set; }

	public EditorHelper(Entity entity)
	{
		EditorEntity = entity;
		Name = entity.Name ?? entity.Piece?.Name;
	}

	public void UpdateFromEditorEntity(bool updateBounds = true)
	{
		Position = EditorEntity.Position;
		Position64 = EditorEntity.Position64;
		Orientation = EditorEntity.Orientation;
		Scale = EditorEntity.Scale;
		LocalTransform = EditorEntity.LocalTransform;
		WorldTransform = EditorEntity.WorldTransform;
		WorldTransformInv = EditorEntity.WorldTransformInv;
		Skeleton = EditorEntity.Skeleton;
		LodLevel = EditorEntity.LodLevel;
		LodDistMax = EditorEntity.LodDistMax;
		LodDistMin = EditorEntity.LodDistMin;
		StreamingDistance = EditorEntity.StreamingDistance;
		CurrentDistance = EditorEntity.CurrentDistance;
		DisableMouseSelect = EditorEntity.DisableMouseSelect;
		NeedsRenderable = EditorEntity.NeedsRenderable;
		Lights = null;
		Batch = null;
		BatchLod = null;
		if (updateBounds || !BoundsUpdated || EditorEntity.PhysicsType != PhysicsObjectType.Static)
		{
			UpdateBounds();
		}
		BoundsUpdated = true;
		UpdateNeedsRenderable();
	}
}
