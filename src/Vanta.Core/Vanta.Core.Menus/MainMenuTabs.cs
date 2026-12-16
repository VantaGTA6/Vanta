using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class MainMenuTabs : UIControl
{
	public UITabStrip TabStrip;

	public List<MainMenuTab> Tabs = new List<MainMenuTab>();

	public MainMenuTab CurrentTab;

	public event UIControlEventHandler OnTabChanged;

	public MainMenuTabs()
	{
		TabStrip = new UITabStrip();
		TabStrip.OnTabSelected += TabStrip_OnTabSelected;
		TabStrip.TabButtonAutoSize = true;
		TabStrip.TabButtonTextShadow = true;
		Add(TabStrip);
	}

	public void AddTab(MainMenuTab tab)
	{
		bool flag = (tab.Visible = Tabs.Count == 0);
		Tabs.Add(tab);
		Add(tab);
		TabStrip.AddButton(tab.Name).Tag = tab;
		if (flag)
		{
			CurrentTab = tab;
		}
	}

	public override void AnchorChildren()
	{
		TabStrip.SetSize(new Vector3(Size.X, 30f, Size.Z));
		Vector3 vector = new Vector3(0f, 30f, 0f);
		Vector3 size = Size - vector;
		foreach (MainMenuTab tab in Tabs)
		{
			tab.SetPosition(vector);
			tab.SetSize(size);
		}
	}

	private void TabStrip_OnTabSelected(UIControl control)
	{
		MainMenuTab mainMenuTab = control.Tag as MainMenuTab;
		foreach (MainMenuTab tab in Tabs)
		{
			tab.Visible = tab == mainMenuTab;
		}
		if (CurrentTab != mainMenuTab)
		{
			CurrentTab = mainMenuTab;
			if (OnTabChanged != null)
			{
				OnTabChanged(this);
			}
		}
	}
}
