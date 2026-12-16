using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class ContentCreateUI : UIFlowbox
{
	public ContentManager ContentMan;

	public UIFieldTextEdit SourceEdit;

	public UIFieldDropdown TypeEdit;

	public UIFieldTextEdit NameEdit;

	public ContentCreateUI(ContentManager contentMan, ContentType typeFilter = ContentType.None)
	{
		ContentMan = contentMan;
		FlowSpacing = new Vector2(0f, 10f);
		SetDesignSize(300f, 150f);
		SourceEdit = new UIFieldTextEdit("Create In", "/ContentDB");
		AddFlow(SourceEdit);
		Dictionary<string, ContentFileTypeInfo> defaultFileTypesDisplay = ContentDB.DefaultFileTypesDisplay;
		string text = "None";
		List<string> list = new List<string>();
		foreach (KeyValuePair<string, ContentFileTypeInfo> item in defaultFileTypesDisplay)
		{
			string key = item.Key;
			ContentFileTypeInfo value = item.Value;
			if (value.Create != null && (typeFilter == ContentType.None || typeFilter == value.Type))
			{
				list.Add(key);
				if (text == "None")
				{
					text = key;
				}
			}
		}
		TypeEdit = new UIFieldDropdown("File Type", text, typable: false, list.ToArray());
		AddFlow(TypeEdit);
		NameEdit = new UIFieldTextEdit("File Name", "");
		AddFlow(NameEdit);
	}

	public bool Validate()
	{
		if (string.IsNullOrEmpty(SourceEdit.Text))
		{
			SourceEdit.TextEdit.Focus();
			return false;
		}
		if (TypeEdit.DropdownVal == "None")
		{
			TypeEdit.Dropdown.Focus();
			return false;
		}
		if (string.IsNullOrEmpty(NameEdit.Text))
		{
			NameEdit.TextEdit.Focus();
			return false;
		}
		return true;
	}

	public void OkPressed(UIDialog d)
	{
		_ = SourceEdit.Text;
		string dropdownVal = TypeEdit.DropdownVal;
		string text = NameEdit.Text;
		ContentDB.DefaultFileTypesDisplay.TryGetValue(dropdownVal, out var value);
		if (value == null)
		{
			return;
		}
		string text2 = text;
		if (text2.EndsWith(value.Extension))
		{
			text2 += value.Extension;
		}
		Func<FilePack> create = value.Create;
		if (create != null)
		{
			FilePack filePack = create();
			if (filePack != null)
			{
				filePack.FilePath = text2;
			}
		}
	}

	public static void ShowDialog(UICanvas canvas, ContentType typeFilter = ContentType.None)
	{
		ContentManager contentManager = canvas?.Scene?.SceneMan?.ContentMan;
		if (contentManager != null)
		{
			ContentCreateUI contentCreateUI = new ContentCreateUI(contentManager, typeFilter);
			UIDialog.Show(canvas, "Create Content Item...", contentCreateUI, UIDialogButtons.OkCancel, contentCreateUI.OkPressed, contentCreateUI.Validate);
		}
	}
}
