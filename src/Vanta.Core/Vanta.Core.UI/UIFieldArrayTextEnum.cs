using System;

namespace Vanta.Core.UI;

public class UIFieldArrayTextEnum<TEnum> : UIField where TEnum : struct, Enum
{
	public UITextEdit TextEdit;

	public UIDropdown Dropdown;

	public string Text
	{
		get
		{
			return TextEdit.Text;
		}
		set
		{
			TextEdit.SetText(value);
		}
	}

	public TEnum EnumVal
	{
		get
		{
			Enum.TryParse<TEnum>(Dropdown.SelectedText, out var result);
			return result;
		}
		set
		{
			Dropdown.SelectItem(value.ToString());
		}
	}

	public UIFieldArrayTextEnum(string textVal, TEnum enumVal)
	{
		HideNameText();
		ControlWidth = (OuterWidth - SidePadding * 3) / 2;
		TextEdit = AddTextEdit(textVal);
		TextEdit.Anchor = NameAnchor;
		TextEdit.OnTextChanged += TextEdit_OnTextChanged;
		ControlLeft = ControlWidth + SidePadding * 2;
		ControlAnchor = UIAnchor.Right | UIAnchor.LeftFrac;
		Dropdown = AddDropdown(typable: false, Enum.GetNames<TEnum>());
		Dropdown.SelectItem(enumVal.ToString());
		Dropdown.OnSelectedItemChanged += Dropdown_OnSelectedItemChanged;
	}

	private void TextEdit_OnTextChanged(UIControl control)
	{
		(Parent as UIFieldArray)?.ItemEdited(this);
	}

	private void Dropdown_OnSelectedItemChanged(UIControl control)
	{
		(Parent as UIFieldArray)?.ItemEdited(this);
	}
}
