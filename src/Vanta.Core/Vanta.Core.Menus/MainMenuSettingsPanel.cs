using System;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class MainMenuSettingsPanel : MainMenuPanel
{
	public MainMenuTabs Tabs;

	public MainMenuSettingsGraphicsTab GraphicsTab;

	public MainMenuSettingsControlsTab ControlsTab;

	public MainMenuSettingsAllTab AllSettingsTab;

	public MainMenuButton ResetButton;

	public MainMenuSettingsPanel()
		: base("Settings")
	{
		CreateBackButton("Cancel");
		CreateOkButton("Apply Settings", ApplyButton_OnClick);
		GraphicsTab = new MainMenuSettingsGraphicsTab();
		ControlsTab = new MainMenuSettingsControlsTab();
		AllSettingsTab = new MainMenuSettingsAllTab();
		Tabs = new MainMenuTabs();
		Tabs.SetDesignSize(1550f, 770f);
		Tabs.SetDesignPosition(40f, 80f);
		Tabs.Anchor = UIAnchor.LeftFrac | UIAnchor.RightFrac | UIAnchor.TopFrac | UIAnchor.BottomFrac;
		Tabs.AddTab(GraphicsTab);
		Tabs.AddTab(ControlsTab);
		Tabs.AddTab(AllSettingsTab);
		Tabs.OnTabChanged += Tabs_OnTabChanged;
		Add(Tabs);
		ResetButton = new MainMenuButton("Reset Settings");
		ResetButton.SetDesignSize(110f, 29f);
		ResetButton.SetDesignPosition(1480f, 80f);
		ResetButton.Anchor = UIAnchor.RightFrac | UIAnchor.TopFrac;
		ResetButton.OnClick += ResetButton_OnClick;
		Add(ResetButton);
	}

	public override void ShowMenu(bool show)
	{
		if (show)
		{
			LoadSettings();
		}
		base.ShowMenu(show);
	}

	public void LoadSettings()
	{
		if (GraphicsTab.Visible)
		{
			GraphicsTab.LoadSettings();
		}
		if (ControlsTab.Visible)
		{
			ControlsTab.LoadSettings();
		}
		if (AllSettingsTab.Visible)
		{
			AllSettingsTab.LoadSettings();
		}
	}

	public void ApplySettings()
	{
		if (GraphicsTab.Visible)
		{
			GraphicsTab.ApplySettings();
		}
		if (ControlsTab.Visible)
		{
			ControlsTab.ApplySettings();
		}
		if (AllSettingsTab.Visible)
		{
			AllSettingsTab.ApplySettings();
		}
		Settings.Save();
	}

	public void ResetSettings()
	{
		if (GraphicsTab.Visible)
		{
			warn("graphics settings", (UIDialog d) =>
			{
				if (d.Result == UIDialogResult.Yes)
				{
					GraphicsTab.ResetSettings();
					finish(requireRestart: false);
				}
			});
		}
		else if (ControlsTab.Visible)
		{
			warn("control settings", (UIDialog d) =>
			{
				if (d.Result == UIDialogResult.Yes)
				{
					ControlsTab.ResetSettings();
					finish(requireRestart: false);
				}
			});
		}
		else
		{
			if (!AllSettingsTab.Visible)
			{
				return;
			}
			warn("all settings", (UIDialog d) =>
			{
				if (d.Result == UIDialogResult.Yes)
				{
					AllSettingsTab.ResetSettings();
					finish(requireRestart: true);
				}
			});
		}
		void finish(bool requireRestart)
		{
			Settings.Save();
			if (requireRestart)
			{
				UIDialog.Show(Canvas, "Restart Required", "Please restart Vanta to finish resetting settings to defaults.", UIDialogButtons.Ok, null);
			}
		}
		void warn(string type, Action<UIDialog> callback)
		{
			UIDialog.Show(Canvas, "Warning!", "Are you sure you want to reset " + type + " to their defaults?", UIDialogButtons.YesNo, callback);
		}
	}

	private void ApplyButton_OnClick(UIControl control, int button)
	{
		ApplySettings();
	}

	private void ResetButton_OnClick(UIControl control, int button)
	{
		ResetSettings();
	}

	private void Tabs_OnTabChanged(UIControl control)
	{
		LoadSettings();
	}
}
