using System.Collections.Generic;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Core.Editor;

public abstract class EditorRayTool : EditorTool
{
	public SceneRayIntersection RayIntersection = new SceneRayIntersection();

	public EditorSelectionItem HoveredItem;

	/// <summary>The mouse is over a simplified model of several objects, seen from afar.</summary>
	public bool TooFarToSelect;

	public float SelectNextDistance;

	public EditorRayTool(EditorScene editor, string id, string name, string desc)
		: base(editor, id, name, desc)
	{
		NeedsCrosshair = true;
	}

	public override void Unequip()
	{
		base.Unequip();
		RayIntersection.Reset();
		HoveredItem = default;
		SelectNextDistance = 0f;
	}

	public override void EditorUpdate(InputManager input, float elapsed)
	{
	}

	protected virtual void UpdateHoveredItem(InputManager input, bool allowSelectNext)
	{
		if (UpdateRayIntersection(input))
		{
			HoveredItem = EditorSelectionItem.Create(in RayIntersection, Editor.SelectionModeHash, Editor.MeshSelectionMode);
		}
		else
		{
			HoveredItem = default;
		}
		TooFarToSelect = HoveredItem is { Type: EditorSelectionType.Entity, Entity.Distant: DistantModel.ManyObjects };
		if (TooFarToSelect)
		{
			HoveredItem = default;
		}
		if (allowSelectNext && EditorScene.EnableSelectBehindSetting.GetBool())
		{
			bool flag = RayIntersection.CurrentHitEntity != null;
			SelectNextDistance = (flag ? RayIntersection.CurrentHitDist : 0f);
		}
	}

	protected virtual bool UpdateRayIntersection(InputManager input)
	{
		RayIntersection.Reset();
		if (input == null)
		{
			return false;
		}
		if (input.MouseControlDisabled)
		{
			return false;
		}
		bool flag = EditorScene.EnableSelectBehindSetting.GetBool();
		JenkHash selectionModeHash = Editor.SelectionModeHash;
		MeshSelectionMode meshSelectionMode = Editor.MeshSelectionMode;
		SceneView sceneView = Editor.CurrentScene?.DefaultView;
		if (flag && !input.HasMoved)
		{
			RayIntersection.MinHitDist = SelectNextDistance;
		}
		else
		{
			SelectNextDistance = 0f;
		}
		if ((meshSelectionMode & MeshSelectionMode.Edge) != 0)
		{
			RayIntersection.EdgeHitDist = EditorScene.SelectMeshEdgeDistSetting.GetFloat();
		}
		if ((meshSelectionMode & MeshSelectionMode.Vertex) != 0)
		{
			RayIntersection.VertexHitDist = EditorScene.SelectMeshVertexDistSetting.GetFloat();
		}
		if ((uint)selectionModeHash == 950613734 || (uint)selectionModeHash == 236172790)
		{
			if ((uint)selectionModeHash == 236172790)
			{
				RayIntersection.Mode = SceneRayIntersectionMode.Light;
			}
		}
		else
		{
			sceneView = Editor.HelpersView;
		}
		if (sceneView == null)
		{
			return false;
		}
		List<SceneViewProjection> projections = sceneView.Projections;
		for (int i = 0; i < projections.Count; i++)
		{
			SceneViewProjection sceneViewProjection = projections[i];
			if (!sceneViewProjection.Level.Use64bitCoords)
			{
				RayIntersection.Ray = sceneViewProjection.GetMouseRay(input);
				sceneViewProjection.RayIntersect(RayIntersection, dynamicOnly: false);
			}
		}
		return true;
	}

	protected void TryDoSelect(in InputBindingState sel, bool add)
	{
		if (HoveredItem is { Type: EditorSelectionType.Entity, Entity: { Distant: DistantModel.OneObject, Level: { } level } distant })
		{
			if (sel.ButtonJustPressed)
			{
				level.SelectDetail(Editor, distant, add);
			}
			return;
		}
		bool flag = EditorScene.EnableSelectDragSetting.GetBool();
		if (flag ? sel.ButtonPressed : sel.ButtonJustPressed)
		{
			EditorSelection currentSelection = Editor.CurrentSelection;
			if (sel.ButtonJustPressed || currentSelection.Items == null)
			{
				Editor.Select(HoveredItem, add);
			}
			else if (flag && !add && !currentSelection.Contains(in HoveredItem))
			{
				Editor.Select(HoveredItem, add: true, addUndoStage: false);
			}
		}
	}
}
