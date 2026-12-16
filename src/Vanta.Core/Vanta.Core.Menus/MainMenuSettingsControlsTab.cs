using System.Collections.Generic;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class MainMenuSettingsControlsTab : MainMenuTab
{
	public MainMenuSettingsList BindingsList;

	public MainMenuSettingsControlsTab()
		: base("Controls")
	{
		SetDesignSize(1500f, 710f);
		UIControl uIControl = new UIControl();
		uIControl.SetDesignSize(1450f, 20f);
		uIControl.SetDesignPosition(20f, 10f);
		uIControl.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		Add(uIControl);
		UIText uIText = new UIText("Control", autosize: true);
		uIText.SetDesignPosition(0f, 0f);
		uIText.Anchor = UIAnchor.Top | UIAnchor.LeftFrac;
		uIControl.Add(uIText);
		UIText uIText2 = new UIText("Mouse", autosize: true);
		uIText2.SetDesignPosition(362.5f, 0f);
		uIText2.Anchor = UIAnchor.Top | UIAnchor.LeftFrac;
		uIControl.Add(uIText2);
		UIText uIText3 = new UIText("Keyboard", autosize: true);
		uIText3.SetDesignPosition(725f, 0f);
		uIText3.Anchor = UIAnchor.Top | UIAnchor.LeftFrac;
		uIControl.Add(uIText3);
		UIText uIText4 = new UIText("Gamepad", autosize: true);
		uIText4.SetDesignPosition(1087.5f, 0f);
		uIText4.Anchor = UIAnchor.Top | UIAnchor.LeftFrac;
		uIControl.Add(uIText4);
		BindingsList = new MainMenuSettingsList(1450f, 670f, 0.7f);
		BindingsList.RightPadding = 30f;
		BindingsList.SetDesignPosition(20f, 40f);
		BindingsList.Anchor = UIAnchor.All;
		BindingsList.SplitFrac = 0.75f;
		Add(BindingsList);
	}

	public void LoadSettings()
	{
		List<MainMenuSettingsItem> list = new List<MainMenuSettingsItem>();
		Dictionary<string, InputBinding> allBindings = InputBindings.AllBindings;
		if (allBindings != null)
		{
			list.Add(new MainMenuSettingsControlsSensitivityItem(BindingsList));
			list.Add(new MainMenuSettingsControlsInvertItem(BindingsList));
			foreach (KeyValuePair<string, InputBinding> item in allBindings)
			{
				list.Add(new MainMenuSettingsControlsItem(BindingsList, item.Value));
			}
		}
		BindingsList.ShowItems(list);
	}

	public void ApplySettings()
	{
		foreach (MainMenuSettingsItem item in BindingsList.Items)
		{
			item.ApplySetting();
		}
	}

	public void ResetSettings()
	{
		foreach (MainMenuSettingsItem item in BindingsList.Items)
		{
			item.ResetSetting();
		}
	}
}
