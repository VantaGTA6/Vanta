using System;

namespace Vanta.Core.UI;

public class UIFieldDropdownEnum<TEnum> : UIFieldDropdown where TEnum : struct, Enum
{
	public Action<TEnum> EnumValChanged;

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

	public UIFieldDropdownEnum(string name, TEnum defaultVal)
		: base(name, defaultVal.ToString(), typable: false, Enum.GetNames<TEnum>())
	{
		Dropdown.OnSelectedItemChanged += Dropdown_OnSelectedItemChanged;
	}

	public void SetValue(TEnum val, bool raiseEvent = true)
	{
		Dropdown.SelectItem(val.ToString(), raiseEvent);
	}

	private void Dropdown_OnSelectedItemChanged(UIControl control)
	{
		Enum.TryParse<TEnum>(Dropdown.SelectedText, out var result);
		if (EnumValChanged != null)
		{
			EnumValChanged(result);
		}
	}
}
