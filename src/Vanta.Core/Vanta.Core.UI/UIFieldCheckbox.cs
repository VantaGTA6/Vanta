using System;

namespace Vanta.Core.UI;

public class UIFieldCheckbox : UIField
{
	public UICheckbox Checkbox;

	public Action<bool> CheckedChanged;

	public bool Checked
	{
		get
		{
			return Checkbox.Checked;
		}
		set
		{
			Checkbox.Checked = value;
		}
	}

	public UIFieldCheckbox(string name, bool defaultVal, string checkText = "Enabled")
		: base(name)
	{
		Checkbox = AddCheckbox(checkText);
		Checkbox.Checked = defaultVal;
		Checkbox.OnClick += Checkbox_OnClick;
	}

	public void SetValue(bool val, bool raiseEvent)
	{
		Checkbox.Checked = val;
		if (raiseEvent && CheckedChanged != null)
		{
			CheckedChanged(Checkbox.Checked);
		}
	}

	private void Checkbox_OnClick(UIControl control, int button)
	{
		if (CheckedChanged != null)
		{
			CheckedChanged(Checkbox.Checked);
		}
	}
}
