using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorSidebarItemPropertiesGroup : UIFieldGroup
{
	public EditorSidebar Sidebar;

	public UIField WIPLabel;

	public UIButton AddToProjectButton;

	public UIControl BaseObjectEditorUI;

	public UIFieldBaseObject BaseObjectField;

	public PrefabCustomiseToolUI PrefabOptionsUI;

	public EditorSidebarItemPropertiesGroup(EditorSidebar owner)
		: base("Properties", "Properties")
	{
		Sidebar = owner;
		WIPLabel = new UIField("   [ WORK IN PROGRESS ]", textOnly: true);
		AddToProjectButton = new UIButton(UIIcons.AddButton.Default, UITextureMode.DistanceField);
		AddToProjectButton.ToolTipText = "Add to project";
		AddToProjectButton.Anchor = UIAnchor.Right | UIAnchor.Top;
		AddToProjectButton.SetDesignPosition(DesignSize.X - 25f, 5f);
		AddToProjectButton.Visible = false;
		AddToProjectButton.OnClick += AddToProjectButton_OnClick;
		TitleBar.Add(AddToProjectButton);
		PrefabOptionsUI = new PrefabCustomiseToolUI(owner.Editor);
	}

	public void SetCurrentSelection(EditorSelection selection)
	{
		BaseObject obj = null;
		Entity entity = null;
		string text = "Nothing selected";
		EditorSelectionItem[] array = selection?.Items;
		if (array != null && array.Length != 0)
		{
			ref EditorSelectionItem reference = ref array[^1];
			text = reference.GetSelectionTitle();
			if (reference.Type == EditorSelectionType.Entity && reference.Entity is PrefabInstance)
			{
				entity = reference.Entity;
			}
			obj = reference.Object;
			if (array.Length > 1)
			{
				text = $"({array.Length} items) {text}";
			}
		}
		SetTitleText(text);
		ShowActions(obj);
		ShowBaseObjectEditorUI(obj);
		ShowBaseObjectField(obj);
		ShowPrefabOptions(entity != null, entity);
		int show;
		if (entity == null)
		{
			UIFieldBaseObject baseObjectField = BaseObjectField;
			show = ((baseObjectField == null || !(baseObjectField.Children?.Count > 1)) ? 1 : 0);
		}
		else
		{
			show = 0;
		}
		ShowWIPLabel((byte)show != 0);
		DoFlowLayout();
	}

	private void ShowWIPLabel(bool show)
	{
		if (WIPLabel.Parent != null)
		{
			Remove(WIPLabel);
		}
		if (show)
		{
			Add(WIPLabel);
		}
	}

	private void ShowActions(BaseObject obj)
	{
		FilePack filePack = obj?.GetProjectFilePack();
		bool flag = filePack != null;
		AddToProjectButton.Visible = flag;
		AddToProjectButton.ToolTipText = (flag ? ("Add " + (filePack?.FileInfo?.Name ?? "file") + " to project") : "Add to project");
		TitleBar.TextRightPadding = (flag ? new Vector2(30f, 0f) : Vector2.Zero);
	}

	private void ShowBaseObjectEditorUI(BaseObject obj)
	{
		if (BaseObjectEditorUI != null)
		{
			Remove(BaseObjectEditorUI);
			BaseObjectEditorUI = null;
		}
		BaseObjectEditorUI = obj?.GetEditorUI(Sidebar.Editor);
		if (BaseObjectEditorUI != null)
		{
			Add(BaseObjectEditorUI);
		}
	}

	private void ShowBaseObjectField(BaseObject obj)
	{
		if (BaseObjectField != null)
		{
			Remove(BaseObjectField);
			BaseObjectField = null;
		}
		if (obj != null)
		{
			BaseObjectField = new UIFieldBaseObject(obj, showHeader: true, Sidebar?.Editor);
			Add(BaseObjectField);
		}
	}

	private void ShowPrefabOptions(bool show, Entity prefabInst = null)
	{
		PrefabOptionsUI.SetPrefabInstance(prefabInst);
		if (show)
		{
			if (PrefabOptionsUI.Parent == null)
			{
				Add(PrefabOptionsUI);
			}
		}
		else if (PrefabOptionsUI.Parent != null)
		{
			Remove(PrefabOptionsUI);
		}
	}

	private void AddToProjectButton_OnClick(UIControl control, int button)
	{
		EditorScene editorScene = Sidebar?.Editor;
		if (editorScene == null)
		{
			return;
		}
		ProjectManager projectMan = editorScene.ProjectMan;
		if (projectMan == null)
		{
			return;
		}
		EditorSelectionItem[] array = editorScene.CurrentSelection?.Items;
		if (array == null)
		{
			return;
		}
		EditorSelectionItem[] array2 = array;
		foreach (EditorSelectionItem editorSelectionItem in array2)
		{
			BaseObject baseObject = editorSelectionItem.Object;
			if (baseObject != null)
			{
				projectMan.AddObjectToProject(baseObject, refreshUI: false);
			}
		}
		projectMan.RaiseAction(ProjectAction.RefreshUI);
	}
}
