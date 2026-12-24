using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorSidebarItemPage : EditorSidebarPage
{
	public EditorSidebarItemPropertiesGroup PropertiesGroup;

	public EditorSidebarItemTransformGroup TransformGroup;

	public UIField EmptyLabel;

	public EditorSidebarItemPage(EditorSidebar owner)
		: base(owner, "Item", 1000)
	{
		PropertiesGroup = new EditorSidebarItemPropertiesGroup(owner);
		TransformGroup = new EditorSidebarItemTransformGroup(owner);
		EmptyLabel = new UIField("Right-click an object to select it", textOnly: true);
		Flowbox.Add(EmptyLabel);
		AddFieldGroup(PropertiesGroup);
		AddFieldGroup(TransformGroup);
		LoadExpandStates();
		Editor.Notify += Editor_Notify;
	}

	private void Editor_Notify(EditorNotifyType type, object arg)
	{
		switch (type)
		{
		case EditorNotifyType.SelectionChanged:
		{
			EditorSelection currentSelection = Editor.CurrentSelection;
			PropertiesGroup.SetCurrentSelection(currentSelection);
			TransformGroup.SetCurrentSelection(currentSelection);
			bool visible = currentSelection != null && currentSelection.Items?.Length > 0;
			PropertiesGroup.Visible = visible;
			TransformGroup.Visible = visible;
			EmptyLabel.Visible = !visible;
			Flowbox.DoFlowLayout();
			break;
		}
		case EditorNotifyType.GameChanged:
			PropertiesGroup.SetCurrentSelection(null);
			TransformGroup.SetCurrentSelection(null);
			break;
		case EditorNotifyType.TransformSpaceChanged:
			TransformGroup.SetCurrentTransformSpace(Editor.TransformSpace);
			break;
		case EditorNotifyType.GizmoModeChanged:
			TransformGroup.SetCurrentGizmoMode(Editor.GizmoMode);
			break;
		}
	}
}
