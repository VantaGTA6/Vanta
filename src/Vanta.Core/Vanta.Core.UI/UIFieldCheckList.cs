using System;
using System.Text;

namespace Vanta.Core.UI;

public class UIFieldCheckList : UIField
{
	public Action<string> ValueChanged;

	public UIFlowbox ChecksContainer;

	public UICheckbox[] CheckBoxes;

	public string CurrentValue;

	public UIFieldCheckList(string name, string defaultVal, params string[] choices)
		: base(name)
	{
		ChecksContainer = new UIFlowbox();
		ChecksContainer.SetDesignPosition(ControlLeft, ControlTop);
		ChecksContainer.SetDesignSize(ControlWidth, ControlHeight);
		ChecksContainer.FlowUpdateDesignSize = false;
		ChecksContainer.Anchor = ControlAnchor;
		if (choices != null)
		{
			CheckBoxes = new UICheckbox[choices.Length];
			for (int i = 0; i < choices.Length; i++)
			{
				UICheckbox uICheckbox = new UICheckbox(choices[i]);
				uICheckbox.TextAutoSize = false;
				uICheckbox.TextAutoEllipsis = true;
				uICheckbox.TextOverflow = false;
				uICheckbox.OnClick += Checkbox_OnClick;
				CheckBoxes[i] = uICheckbox;
				ChecksContainer.Add(uICheckbox);
			}
			ChecksContainer.DoFlowLayout();
		}
		SetDesignSize(OuterWidth, ChecksContainer.Size.Y);
		Add(ChecksContainer);
		SetValue(defaultVal, raiseEvent: false);
	}

	public void SetValue(string value, bool raiseEvent)
	{
		string[] array = value?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (array != null && CheckBoxes != null)
		{
			UICheckbox[] checkBoxes = CheckBoxes;
			foreach (UICheckbox uICheckbox in checkBoxes)
			{
				if (uICheckbox == null)
				{
					continue;
				}
				uICheckbox.Checked = false;
				string text = uICheckbox.Text;
				if (string.IsNullOrEmpty(text))
				{
					continue;
				}
				string[] array2 = array;
				for (int j = 0; j < array2.Length; j++)
				{
					if (array2[j] == text)
					{
						uICheckbox.Checked = true;
						break;
					}
				}
			}
		}
		else if (CheckBoxes != null)
		{
			UICheckbox[] checkBoxes = CheckBoxes;
			foreach (UICheckbox uICheckbox2 in checkBoxes)
			{
				if (uICheckbox2 != null)
				{
					uICheckbox2.Checked = false;
				}
			}
		}
		CurrentValue = value;
		if (raiseEvent && ValueChanged != null)
		{
			ValueChanged(CurrentValue);
		}
	}

	private void Checkbox_OnClick(UIControl control, int button)
	{
		if (CheckBoxes == null)
		{
			return;
		}
		StringBuilder stringBuilder = new StringBuilder();
		UICheckbox[] checkBoxes = CheckBoxes;
		foreach (UICheckbox uICheckbox in checkBoxes)
		{
			if (uICheckbox != null && uICheckbox.Checked)
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append(", ");
				}
				stringBuilder.Append(uICheckbox.Text);
			}
		}
		CurrentValue = stringBuilder.ToString();
		if (ValueChanged != null)
		{
			ValueChanged(CurrentValue);
		}
	}
}
