using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorDeleteTool : EditorRayTool
{
	public class DeleteToolUI : UIFlowbox
	{
		public EditorDeleteTool Tool;

		public EditorScene Editor;

		public UIField ItemsLabel;

		public UIField FilesLabel;

		public UIField ButtonField;

		public UIButton DeleteButton;

		public UIFieldGroup OptionsGroup;

		public UICheckbox MouseVisCheck;

		private HashSet<GameArchiveFileInfo> FileInfosTemp = new HashSet<GameArchiveFileInfo>();

		public DeleteToolUI(EditorDeleteTool tool)
		{
			Tool = tool;
			Editor = tool.Editor;
			FlowSpacing = new Vector2(0f);
			ItemsLabel = new UIField("Nothing selected", textOnly: true);
			FilesLabel = new UIField("", textOnly: true);
			ButtonField = new UIFieldButtons();
			DeleteButton = ButtonField.AddButton("Delete", 2f, 100f);
			DeleteButton.OnClick += DeleteButton_OnClick;
			UIFlowbox uIFlowbox = new UIFlowbox
			{
				FlowSpacing = new Vector2(8f)
			};
			uIFlowbox.Add(ItemsLabel);
			uIFlowbox.Add(FilesLabel);
			uIFlowbox.Add(ButtonField);
			uIFlowbox.DoFlowLayout();
			Add(uIFlowbox);
			OptionsGroup = new UIFieldGroup("DeleteToolOptions", "Options");
			MouseVisCheck = new UICheckbox("Enable when mouse visible");
			MouseVisCheck.Checked = !tool.DisableWhenMouseVisible;
			MouseVisCheck.OnClick += MouseVisCheck_OnClick;
			OptionsGroup.Add(MouseVisCheck);
			OptionsGroup.DoFlowLayout();
			Add(OptionsGroup);
			DoFlowLayout();
			Editor.Notify += Editor_Notify;
			OnAddedToParent += ToolUI_OnAddedToParent;
		}

		private void ToolUI_OnAddedToParent(UIControl control)
		{
			UpdateFromSelection();
		}

		private void Editor_Notify(EditorNotifyType type, object arg)
		{
			if (Parent != null && (type == EditorNotifyType.SelectionChanged || type == EditorNotifyType.GameChanged))
			{
				Editor.UIInvoke(UpdateFromSelection);
			}
		}

		private void UpdateFromSelection()
		{
			EditorSelection currentSelection = Editor.CurrentSelection;
			EditorSelectionItem[] array = currentSelection?.Items;
			if (array == null || array.Length == 0)
			{
				ItemsLabel.SetNameText("Nothing selected");
				FilesLabel.SetNameText("");
				DeleteButton.Visible = false;
				return;
			}
			bool flag = currentSelection.CanDelete();
			string nameText = ((!flag) ? "Cannot delete:" : (currentSelection?.Title ?? "Nothing selected"));
			ItemsLabel.SetNameText(nameText);
			DeleteButton.Visible = flag;
			nameText = "";
			if (flag)
			{
				string text = "";
				int num = 0;
				FileInfosTemp.Clear();
				EditorSelectionItem[] array2 = array;
				foreach (EditorSelectionItem editorSelectionItem in array2)
				{
					GameArchiveFileInfo gameArchiveFileInfo = editorSelectionItem.Object?.GetProjectFilePack()?.FileInfo;
					if (gameArchiveFileInfo != null && !FileInfosTemp.Contains(gameArchiveFileInfo))
					{
						FileInfosTemp.Add(gameArchiveFileInfo);
						num++;
						if (string.IsNullOrEmpty(text))
						{
							text = gameArchiveFileInfo.Name;
						}
					}
				}
				FileInfosTemp.Clear();
				if (num > 0)
				{
					nameText = "from: " + ((num == 1) ? text : $"{num} files");
				}
			}
			else
			{
				nameText = Editor.CurrentSelection.PreventDeleteReason();
				if (nameText == null)
				{
					nameText = "";
				}
			}
			FilesLabel.SetNameText(nameText);
		}

		private void DeleteButton_OnClick(UIControl control, int button)
		{
			Editor.DeleteSelection();
		}

		private void MouseVisCheck_OnClick(UIControl control, int button)
		{
			Tool.DisableWhenMouseVisible = !MouseVisCheck.Checked;
		}
	}

	public DeleteToolUI UI;

	public bool DisableWhenMouseVisible = true;

	public (string, string)[] EnabledInputHints = new (string, string)[2]
	{
		("Fire (Hold)", "Delete"),
		("Fire2", "Select Items")
	};

	public EditorDeleteTool(EditorScene editor)
		: base(editor, "Delete", "Delete", "Delete objects")
	{
		OptionsUI = (UI = new DeleteToolUI(this));
		ForceOptionsUI = true;
		IconTexture = Player.GetHotbarIcon("HotbarDelete");
	}

	public override void Equip(Player player)
	{
		base.Equip(player);
		Editor.SelectionColourOverride = new ColourF(1f, 0f, 0f, 1f);
		Editor.SelectionColourOverrideFill = 0.25f;
		Editor.SelectionColourOverrideHover = 0.5f;
		Editor.EnableSelectionColourOverride = true;
	}

	public override void Unequip()
	{
		base.Unequip();
		Editor.EnableSelectionColourOverride = false;
	}

	public override void EditorUpdate(InputManager input, float elapsed)
	{
		InputBindingState state = input.GetState("Fire");
		InputBindingState sel = input.GetState("Fire2");
		bool add = input.IsButtonPressed("SelectAdd");
		bool flag = !DisableWhenMouseVisible || !input.MouseCursorVisible;
		UpdateInputHints(flag ? EnabledInputHints : null);
		UpdateHoveredItem(input, sel.ButtonJustReleased);
		TryDoSelect(in sel, add);
		if (flag)
		{
			int valueOrDefault = (Editor.CurrentSelection?.Items?.Length).GetValueOrDefault();
			if (state.ButtonPressed && valueOrDefault > 1 && !Editor.CurrentSelection.Contains(in HoveredItem))
			{
				HoveredItem = default;
			}
			if (state.ButtonJustPressed && valueOrDefault <= 1)
			{
				Editor.Select(HoveredItem);
			}
			if (state.ButtonHoldTrigger)
			{
				Editor.DeleteSelection();
			}
		}
	}
}
