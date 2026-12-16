using System.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorSidebarItemTransformGroup : UIFieldGroup
{
	public EditorScene Editor;

	public UIFieldChoicebox SpaceEdit;

	public UIFieldVec3Edit PositionEdit;

	public UIFieldQuatEdit RotationEdit;

	public UIFieldVec3Edit ScaleEdit;

	public GizmoSettingsUI GizmoSettings;

	private bool ValueDragging;

	private bool LocalSpace;

	public EditorSidebarItemTransformGroup(EditorSidebar owner)
		: base("Transform", "Transform")
	{
		Editor = owner.Editor;
		NeedsUpdate = true;
		LocalSpace = Editor.TransformSpace == EditorTransformSpace.ObjectSpace;
		SpaceEdit = new UIFieldChoicebox("", GetTransformSpaceString(Editor.TransformSpace), "Object Space", "World Space");
		PositionEdit = new UIFieldVec3Edit("Position", Vector3.Zero, " m");
		RotationEdit = new UIFieldQuatEdit("Rotation", Quaternion.Identity);
		ScaleEdit = new UIFieldVec3Edit("Scale", Vector3.One, null);
		GizmoSettings = new GizmoSettingsUI(Editor.Gizmo);
		SpaceEdit.ChoiceChanged = SpaceEdit_ChoiceChanged;
		PositionEdit.ValueChanged = PositionEdit_ValueChanged;
		PositionEdit.ValueDrag = PositionEdit_ValueDrag;
		RotationEdit.ValueChanged = RotationEdit_ValueChanged;
		RotationEdit.ValueDrag = RotationEdit_ValueDrag;
		ScaleEdit.ValueChanged = ScaleEdit_ValueChanged;
		ScaleEdit.ValueDrag = ScaleEdit_ValueDrag;
		Add(SpaceEdit);
		Add(PositionEdit);
		Add(RotationEdit);
		Add(ScaleEdit);
		Add(GizmoSettings);
		DoFlowLayout();
	}

	public void SetCurrentTransformSpace(EditorTransformSpace space)
	{
		LocalSpace = space == EditorTransformSpace.ObjectSpace;
		SpaceEdit?.SetValue(GetTransformSpaceString(space), raiseEvent: false);
	}

	public void SetCurrentGizmoMode(GizmoMode mode)
	{
		GizmoSettings?.SetCurrentGizmoMode(mode);
	}

	public void SetCurrentSelection(EditorSelection selection)
	{
	}

	public override void Update()
	{
		base.Update();
		if (!ValueDragging)
		{
			EditorSelection editorSelection = Editor?.CurrentSelection;
			if (editorSelection != null)
			{
				editorSelection.GetTransform(out var pos, out var ori, out var sca, LocalSpace);
				PositionEdit.SetValue(in pos, raiseEvent: false);
				RotationEdit.SetValue(in ori, raiseEvent: false);
				ScaleEdit.SetValue(in sca, raiseEvent: false);
			}
		}
	}

	private void SpaceEdit_ChoiceChanged(string val)
	{
		Editor?.SetTransformSpace(GetTransformSpaceForEditor(val));
		LocalSpace = Editor.TransformSpace == EditorTransformSpace.ObjectSpace;
	}

	private void PositionEdit_ValueChanged(Vector3 pos)
	{
		Editor.SetGizmoMode(GizmoMode.Move, allowTransform: true);
		Editor.SelectionTransformPosition(pos, Vector3.Zero, ValueDragging, LocalSpace);
	}

	private void RotationEdit_ValueChanged(Quaternion rot)
	{
		Editor.SetGizmoMode(GizmoMode.Rotate, allowTransform: true);
		Editor.SelectionTransformRotation(rot, ValueDragging, LocalSpace);
	}

	private void ScaleEdit_ValueChanged(Vector3 sca)
	{
		Editor.SetGizmoMode(GizmoMode.Scale, allowTransform: true);
		Editor.SelectionTransformScale(sca, ValueDragging, LocalSpace);
	}

	private void PositionEdit_ValueDrag(bool pressed)
	{
		ValueDragging = pressed;
		Editor.SetGizmoMode(GizmoMode.Move, allowTransform: true);
		Editor.SelectionTransformDrag(EditorActions.Move, pressed);
	}

	private void RotationEdit_ValueDrag(bool pressed)
	{
		ValueDragging = pressed;
		Editor.SetGizmoMode(GizmoMode.Rotate, allowTransform: true);
		Editor.SelectionTransformDrag(EditorActions.Rotate, pressed);
	}

	private void ScaleEdit_ValueDrag(bool pressed)
	{
		ValueDragging = pressed;
		Editor.SetGizmoMode(GizmoMode.Scale, allowTransform: true);
		Editor.SelectionTransformDrag(EditorActions.Scale, pressed);
	}

	private string GetTransformSpaceString(EditorTransformSpace space)
	{
		if (space == EditorTransformSpace.ObjectSpace || space != EditorTransformSpace.WorldSpace)
		{
			return "Object Space";
		}
		return "World Space";
	}

	private string GetTransformSpaceForEditor(string spaceStr)
	{
		if (spaceStr == "Object Space" || !(spaceStr == "World Space"))
		{
			return "ObjectSpace";
		}
		return "WorldSpace";
	}
}
