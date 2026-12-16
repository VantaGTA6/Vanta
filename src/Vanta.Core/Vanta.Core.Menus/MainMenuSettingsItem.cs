using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class MainMenuSettingsItem : UIControl
{
	public MainMenuSettingsList List;

	public float ControlWidth;

	public float ControlX;

	public string TitleText;

	public UIText TitleLabel;

	public UITextEdit ValueTextbox;

	public UICheckbox ValueCheckbox;

	public UIChoicebox ValueDropdown;

	public Setting Setting;

	protected MainMenuSettingsItem(MainMenuSettingsList list)
	{
		List = list;
		DrawBacking = true;
		BackColour = new ColourF(0f, 0f, 0f, 0.9f);
		float x = list.DesignSize.X;
		SetDesignSize(x, 30f);
		ControlWidth = x * list.SplitFrac;
		ControlX = x - ControlWidth - list.RightPadding;
	}

	public MainMenuSettingsItem(MainMenuSettingsList list, Setting setting)
		: this(list)
	{
		Setting = setting;
		AddTitle(setting.Name);
		if (setting.Type == SettingType.Bool)
		{
			AddCheckbox(setting.GetBool());
		}
		else if (setting.DropDownOptions != null)
		{
			AddDropdown(setting.DropDownOptions, setting.ToString());
		}
		else
		{
			AddTextbox(setting.ToString());
		}
	}

	protected void AddTitle(string text)
	{
		TitleText = text;
		TitleLabel = new UIText(text);
		TitleLabel.SetDesignPosition(5f, 5f);
		TitleLabel.SetDesignSize(ControlX, 30f);
		TitleLabel.Anchor = UIAnchor.Top | UIAnchor.LeftFrac | UIAnchor.RightFrac;
		TitleLabel.TextAutoEllipsis = true;
		TitleLabel.TextOffset = new Vector2(3f, 0f);
		Add(TitleLabel);
	}

	protected void AddTextbox(string text)
	{
		ValueTextbox = new UITextEdit();
		ValueTextbox.SetDesignPosition(ControlX, 5f);
		ValueTextbox.SetDesignSize(ControlWidth, 20f);
		ValueTextbox.Anchor = UIAnchor.Top | UIAnchor.LeftFrac | UIAnchor.RightFrac;
		ValueTextbox.SetText(text);
		Add(ValueTextbox);
	}

	protected void AddCheckbox(bool check)
	{
		ValueCheckbox = new UICheckbox("Enable");
		ValueCheckbox.SetDesignPosition(ControlX, 5f);
		ValueCheckbox.Anchor = UIAnchor.Top | UIAnchor.LeftFrac;
		ValueCheckbox.Checked = check;
		Add(ValueCheckbox);
	}

	protected void AddDropdown(string[] options, string selected)
	{
		ValueDropdown = new UIChoicebox();
		ValueDropdown.SetDesignPosition(ControlX, 5f);
		ValueDropdown.SetDesignSize(Math.Min(ControlWidth, 300f), 20f);
		ValueDropdown.Anchor = UIAnchor.Top | UIAnchor.LeftFrac | UIAnchor.RightFrac;
		ValueDropdown.AddItems(options);
		ValueDropdown.SelectItem(selected);
		ValueDropdown.MButton.TextAlign = UITextAlign.Left;
		ValueDropdown.MButton.TextOffset = new Vector2(5f, 0f);
		Add(ValueDropdown);
	}

	public virtual void ApplySetting()
	{
		if (ValueCheckbox != null)
		{
			bool value = ValueCheckbox.Checked;
			Setting.Set(value);
		}
		else if (ValueDropdown != null)
		{
			string selectedText = ValueDropdown.SelectedText;
			Setting.Parse(selectedText);
		}
		else
		{
			string text = ValueTextbox.Text;
			Setting.Parse(text);
		}
	}

	public virtual void ResetSetting()
	{
		Setting?.Reset();
	}
}
