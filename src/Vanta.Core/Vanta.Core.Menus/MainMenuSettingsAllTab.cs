using System.Collections.Generic;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class MainMenuSettingsAllTab : MainMenuTab
{
	public MainMenuSettingsList SettingsList;

	public MainMenuSettingsAllTab()
		: base("All Settings")
	{
		SetDesignSize(1500f, 710f);
		UIText uIText = new UIText("Settings are a work in progress. Edit the raw values here at your own risk!");
		uIText.SetDesignSize(1450f, 30f);
		uIText.SetDesignPosition(20f, 10f);
		uIText.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		Add(uIText);
		SettingsList = new MainMenuSettingsList(1450f, 670f, 0.7f);
		SettingsList.RightPadding = 30f;
		SettingsList.SetDesignPosition(20f, 40f);
		SettingsList.Anchor = UIAnchor.All;
		Add(SettingsList);
	}

	public void LoadSettings()
	{
		List<MainMenuSettingsItem> list = new List<MainMenuSettingsItem>();
		foreach (KeyValuePair<string, Setting> allSetting in Settings.AllSettings)
		{
			list.Add(new MainMenuSettingsItem(SettingsList, allSetting.Value));
		}
		list.Sort((MainMenuSettingsItem a, MainMenuSettingsItem b) => a.TitleText.CompareTo(b.TitleText));
		SettingsList.ShowItems(list);
	}

	public void ApplySettings()
	{
		foreach (MainMenuSettingsItem item in SettingsList.Items)
		{
			item.ApplySetting();
		}
	}

	public void ResetSettings()
	{
		foreach (KeyValuePair<string, Setting> allSetting in Settings.AllSettings)
		{
			allSetting.Value.Reset();
		}
	}
}
