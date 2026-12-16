using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorSidebarItemDeleteGroup : UIFieldGroup
{
	public EditorScene Editor;

	public UIField ItemsLabel;

	public UIField FilesLabel;

	public UIField ButtonField;

	public UIButton DeleteButton;

	public EditorSidebarItemDeleteGroup(EditorSidebar owner)
		: base("Delete", "Delete")
	{
		Editor = owner.Editor;
		ItemsLabel = new UIField("(Nothing selected)", textOnly: true);
		FilesLabel = new UIField("", textOnly: true);
		ButtonField = new UIFieldButtons();
		DeleteButton = ButtonField.AddButton("Delete", 0f, 80f);
		DeleteButton.OnClick += DeleteButton_OnClick;
		AddField(ItemsLabel);
		AddField(FilesLabel);
		AddField(ButtonField);
		Editor.ProjectMan.OnSelectionChanged += ProjectMan_OnSelectionChanged;
	}

	public void SetCurrentSelection(EditorSelection selection)
	{
		if (selection == null)
		{
			FilesLabel.SetNameText("");
			DeleteButton.Visible = false;
			return;
		}
		bool flag = selection.CanDelete();
		string nameText = (flag ? ("Delete: " + (selection?.Title ?? "(Nothing selected)")) : "Cannot delete:");
		ItemsLabel.SetNameText(nameText);
		DeleteButton.Visible = flag;
		if (selection.Items == null || selection.Items.Length == 0)
		{
			FilesLabel.SetNameText("");
			DeleteButton.Visible = false;
		}
	}

	private void ProjectMan_OnSelectionChanged(ProjectItem[] selection)
	{
		string nameText = "";
		if (selection != null && selection.Length != 0 && selection[0] != null)
		{
			nameText = "from: " + ((selection.Length == 1) ? selection[0].Name : $"{selection.Length} files");
		}
		string text = Editor.CurrentSelection.PreventDeleteReason();
		if (!string.IsNullOrEmpty(text))
		{
			nameText = text;
		}
		FilesLabel.SetNameText(nameText);
	}

	private void DeleteButton_OnClick(UIControl control, int button)
	{
		Editor.Delete();
	}
}
