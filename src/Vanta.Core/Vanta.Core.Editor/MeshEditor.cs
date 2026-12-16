using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Editor;

public class MeshEditor
{
	public EditorScene Editor;

	public bool Enabled = true;

	public Camera Camera;

	public SceneViewProjection Projection;

	public EditorSelection CurrentSelection;

	public MeshSelectionMode SelectionMode;

	public SimpleCache<Mesh, MeshEditorItem> MeshCache = new SimpleCache<Mesh, MeshEditorItem>();

	public List<Entity> BaseEntities = new List<Entity>();

	public List<Entity> OverEntities = new List<Entity>();

	private HashSet<MeshEditorItem> TransformItems = new HashSet<MeshEditorItem>();

	private HashSet<Entity> TransformEntities = new HashSet<Entity>();

	private bool ResetCacheFlag;

	public MeshEditor(EditorScene editor)
	{
		Editor = editor;
	}

	public void EditorUpdate(InputManager input, float elapsed)
	{
		if (!Enabled)
		{
			Camera = null;
			Projection = null;
			CurrentSelection = null;
			MeshCache.Clear();
			return;
		}
		MeshCache.BeginFrame();
		if (ResetCacheFlag)
		{
			MeshCache.Clear();
			ResetCacheFlag = false;
		}
		SceneView overlayView = Editor.OverlayView;
		EditorSelection currentSelection = Editor.CurrentSelection;
		Camera = overlayView.Camera;
		CurrentSelection = currentSelection;
		Projection = overlayView.FindProjection(Editor.CurrentLevel);
		if (Projection == null)
		{
			return;
		}
		if (SelectionMode != Editor.MeshSelectionMode)
		{
			SelectionMode = Editor.MeshSelectionMode;
		}
		EditorSelectionItem[] items = currentSelection.Items;
		if (items != null)
		{
			for (int i = 0; i < items.Length; i++)
			{
				EnsureItem(in items[i], selected: true, hovered: false);
			}
		}
		if (!Editor.HoveredItem.IsEmpty())
		{
			EnsureItem(in Editor.HoveredItem, selected: false, hovered: true);
		}
		if (MeshCache.Current.Count <= 0)
		{
			return;
		}
		foreach (KeyValuePair<Mesh, MeshEditorItem> item in MeshCache.Current)
		{
			MeshEditorItem value = item.Value;
			value.ProcessUpdates();
			if (value.BaseEntity != null && value.OverEntity != null)
			{
				BaseEntities.Add(value.BaseEntity);
				OverEntities.Add(value.OverEntity);
			}
		}
		for (int j = 0; j < BaseEntities.Count; j++)
		{
			Entity entity = BaseEntities[j];
			if (entity.Piece != null)
			{
				Projection.Entities.Add(entity);
			}
		}
		for (int k = 0; k < OverEntities.Count; k++)
		{
			Entity entity2 = OverEntities[k];
			if (entity2.Piece != null)
			{
				Projection.Entities.Add(entity2);
			}
		}
		BaseEntities.Clear();
		OverEntities.Clear();
	}

	private MeshEditorItem EnsureItem(in EditorSelectionItem item, bool selected, bool hovered)
	{
		if (item.Entity == null)
		{
			return null;
		}
		switch (item.Type)
		{
		case EditorSelectionType.Model:
		{
			Mesh[] array = item.Model?.Meshes;
			if (array != null)
			{
				EditorSelectionItem item2 = item;
				item2.Type = EditorSelectionType.Mesh;
				Mesh[] array2 = array;
				foreach (Mesh mesh in array2)
				{
					if (mesh == null)
					{
						continue;
					}
					item2.Mesh = mesh;
					item2.Bone = null;
					if (mesh.BoneIndex >= 0)
					{
						Skeleton skeleton = item.Entity?.Skeleton ?? item.Piece?.Skeleton;
						if (skeleton != null)
						{
							item2.Bone = skeleton.GetBone(mesh.BoneIndex);
						}
					}
					EnsureItem(in item2, selected, hovered);
				}
			}
			return null;
		}
		default:
			return null;
		case EditorSelectionType.MeshFace:
		case EditorSelectionType.MeshEdge:
		case EditorSelectionType.MeshVertex:
		case EditorSelectionType.Mesh:
		{
			Mesh key = item.Mesh;
			if (key == null)
			{
				return null;
			}
			if (!MeshCache.TryGet(in key, out var val))
			{
				val = new MeshEditorItem(key);
				MeshCache.Create(in key, in val);
			}
			if (selected | hovered)
			{
				val.UpdateFrom(in item, selected, hovered);
			}
			return val;
		}
		}
	}

	public void SetBaseMeshColour(in ColourF colour)
	{
		EditorScene.MeshEditorBaseColourSetting.Set(colour.ToVector4());
		ResetCacheFlag = true;
	}

	public void SetEdgeMeshColour(in ColourF colour)
	{
		EditorScene.MeshEditorEdgeColourSetting.Set(colour.ToVector4());
		ResetCacheFlag = true;
	}

	public void ApplyTransform(EditorSelection selection, in Matrix4x4 x, bool local = false)
	{
		CollectTransformItems(selection.Items);
		if (TransformItems.Count != 0)
		{
			foreach (MeshEditorItem transformItem in TransformItems)
			{
				transformItem.ApplyTransform(in x, local);
			}
		}
		FinalizeTransformItems(updateBounds: true);
	}

	public void DeleteSelection(EditorSelection selection, bool undelete)
	{
		EditorSelectionItem[] items = selection.Items;
		if (items == null)
		{
			return;
		}
		HashSet<MeshEditorItem> hashSet = new HashSet<MeshEditorItem>();
		HashSet<Entity> hashSet2 = new HashSet<Entity>();
		if (!undelete)
		{
			for (int i = 0; i < items.Length; i++)
			{
				EditorSelectionItem item = items[i];
				MeshEditorItem meshEditorItem = EnsureItem(in item, selected: false, hovered: false);
				if (meshEditorItem == null)
				{
					continue;
				}
				switch (item.Type)
				{
				case EditorSelectionType.MeshFace:
					if (item.MeshPolygonID >= 0)
					{
						meshEditorItem.AddDeletePoly(item.MeshPolygonID);
						item.Mesh.GetPolygon(item.MeshPolygonID, out var p);
						for (int j = 0; j < p.TriangleCount; j++)
						{
							meshEditorItem.AddDeleteFace((int)p.TriangleIndex + j);
						}
					}
					else
					{
						meshEditorItem.AddDeleteFace(item.MeshFaceID);
					}
					break;
				case EditorSelectionType.MeshEdge:
					meshEditorItem.AddDeleteEdge(item.MeshEdgeID);
					break;
				case EditorSelectionType.MeshVertex:
					meshEditorItem.AddDeleteVert(item.MeshVertexID);
					break;
				default:
					continue;
				}
				if (hashSet.Add(meshEditorItem))
				{
					meshEditorItem.EditorTransform = item.GetMeshEditorTransform();
				}
				if (item.Entity != null)
				{
					hashSet2.Add(item.Entity);
				}
			}
			if (hashSet.Count == 0)
			{
				return;
			}
			EditorUndoStateSet undoStates = selection.UndoStates;
			if (undoStates.MeshStates == null)
			{
				undoStates.MeshStates = new MeshEditorUndoStateSet();
			}
			foreach (MeshEditorItem item3 in hashSet)
			{
				item3.ApplyDelete(undoStates.MeshStates);
			}
			if (hashSet.Count == undoStates.MeshStates.Deletions?.Count)
			{
			}
		}
		else
		{
			EditorUndoStateSet undoStates2 = selection.UndoStates;
			if (undoStates2.MeshStates == null)
			{
				return;
			}
			for (int k = 0; k < items.Length; k++)
			{
				EditorSelectionItem item2 = items[k];
				MeshEditorItem meshEditorItem2 = EnsureItem(in item2, selected: false, hovered: false);
				if (meshEditorItem2 != null)
				{
					hashSet.Add(meshEditorItem2);
					if (item2.Entity != null)
					{
						hashSet2.Add(item2.Entity);
					}
				}
			}
			if (hashSet.Count == 0)
			{
				return;
			}
			_ = hashSet.Count == undoStates2.MeshStates.Deletions?.Count;
			foreach (MeshEditorItem item4 in hashSet)
			{
				item4.ApplyUnDelete(undoStates2.MeshStates);
			}
		}
		foreach (Entity item5 in hashSet2)
		{
			item5.Piece?.UpdateBounds();
			item5.UpdateBounds();
		}
	}

	public void CreateUndoSnapshot(EditorSelection selection, bool redo)
	{
		if (selection != null)
		{
			EditorUndoStateSet editorUndoStateSet = (redo ? selection.RedoStates : selection.UndoStates);
			if (editorUndoStateSet != null && selection.RedoAction is EditorTransformAction)
			{
				CreateTransformSnapshot(selection, editorUndoStateSet);
			}
		}
	}

	public void ApplyUndoSnapshot(EditorSelection selection, bool redo)
	{
		if (selection != null)
		{
			EditorUndoStateSet editorUndoStateSet = (redo ? selection.RedoStates : selection.UndoStates);
			if (editorUndoStateSet != null && editorUndoStateSet.MeshStates != null && selection.RedoAction is EditorTransformAction)
			{
				ApplyTransformSnapshot(selection, editorUndoStateSet);
			}
		}
	}

	private void CreateTransformSnapshot(EditorSelection selection, EditorUndoStateSet states)
	{
		CollectTransformItems(selection.Items);
		if (TransformItems.Count != 0)
		{
			states.MeshStates = new MeshEditorUndoStateSet();
			foreach (MeshEditorItem transformItem in TransformItems)
			{
				transformItem.CreateTransformSnapshot(states.MeshStates);
			}
		}
		FinalizeTransformItems(updateBounds: false);
	}

	private void ApplyTransformSnapshot(EditorSelection selection, EditorUndoStateSet states)
	{
		CollectTransformItems(selection.Items);
		if (TransformItems.Count != 0)
		{
			foreach (MeshEditorItem transformItem in TransformItems)
			{
				transformItem.ApplyTransformSnapshot(states.MeshStates);
			}
		}
		FinalizeTransformItems(updateBounds: true);
	}

	private void CollectTransformItems(EditorSelectionItem[] items)
	{
		if (items == null)
		{
			return;
		}
		for (int i = 0; i < items.Length; i++)
		{
			EditorSelectionItem item = items[i];
			MeshEditorItem meshEditorItem = EnsureItem(in item, selected: false, hovered: false);
			Mesh mesh = meshEditorItem?.Source;
			if (mesh == null)
			{
				continue;
			}
			switch (item.Type)
			{
			case EditorSelectionType.MeshFace:
				if (item.MeshPolygonID >= 0)
				{
					mesh.GetPolygon(item.MeshPolygonID, out var p);
					for (int j = 0; j < p.TriangleCount; j++)
					{
						mesh.GetTriangleIndices((int)p.TriangleIndex + j, out var ind3, out var ind4, out var ind5);
						meshEditorItem.AddTransformVert(ind3);
						meshEditorItem.AddTransformVert(ind4);
						meshEditorItem.AddTransformVert(ind5);
					}
				}
				else
				{
					mesh.GetTriangleIndices(item.MeshFaceID, out var ind6, out var ind7, out var ind8);
					meshEditorItem.AddTransformVert(ind6);
					meshEditorItem.AddTransformVert(ind7);
					meshEditorItem.AddTransformVert(ind8);
				}
				break;
			case EditorSelectionType.MeshEdge:
			{
				mesh.GetEdgeIndices(item.MeshEdgeID, out var ind, out var ind2);
				meshEditorItem.AddTransformVert(ind);
				meshEditorItem.AddTransformVert(ind2);
				break;
			}
			case EditorSelectionType.MeshVertex:
				meshEditorItem.AddTransformVert(item.MeshVertexID);
				break;
			default:
				continue;
			}
			if (TransformItems.Add(meshEditorItem))
			{
				meshEditorItem.EditorTransform = item.GetMeshEditorTransform();
			}
			if (item.Entity != null)
			{
				TransformEntities.Add(item.Entity);
			}
		}
	}

	private void FinalizeTransformItems(bool updateBounds)
	{
		if (updateBounds && TransformEntities.Count > 0)
		{
			foreach (Entity transformEntity in TransformEntities)
			{
				transformEntity.Piece?.UpdateBounds();
				transformEntity.UpdateBounds();
			}
		}
		TransformEntities.Clear();
		TransformItems.Clear();
	}
}
