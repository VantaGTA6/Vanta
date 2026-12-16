using System;

namespace Vanta.Core.UI;

public class UIFieldDropdown : UIField
{
	public UIDropdown Dropdown;

	public Action<string> DropdownChanged;

	public string DropdownVal
	{
		get
		{
			return Dropdown.SelectedText;
		}
		set
		{
			Dropdown.SelectItem(value);
		}
	}

	public bool NumbersOnly
	{
		get
		{
			return Dropdown.Textbox.NumbersOnly;
		}
		set
		{
			Dropdown.Textbox.NumbersOnly = value;
		}
	}

	public UIFieldDropdown(string name, string defaultVal, bool typable, params string[] choices)
		: base(name)
	{
		Dropdown = AddDropdown(typable, choices);
		Dropdown.SelectItem(defaultVal);
		Dropdown.OnSelectedItemChanged += Dropdown_OnSelectedItemChanged;
	}

	public void SetValue(string val, bool raiseEvent = true)
	{
		Dropdown.SelectItem(val, raiseEvent);
	}

	private void Dropdown_OnSelectedItemChanged(UIControl control)
	{
		if (DropdownChanged != null)
		{
			DropdownChanged(Dropdown.SelectedText);
		}
	}
}
