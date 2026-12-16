using System.Collections.Generic;
using System.Numerics;

namespace Vanta.Core.UI;

public class UITabManager<TPage> where TPage : UIControl, UITabPage
{
	public UIControl Target;

	public UITabStrip TabStrip;

	public List<TPage> Pages = new List<TPage>();

	public TPage CurrentPage;

	public float TabButtonSpacing = 3f;

	public bool TabStripVertical = true;

	public UIAnchor TabStripAnchor;

	public Vector2 TabStripPos = new Vector2(-29f, 25f);

	public Vector2 TabStripSize = new Vector2(29f, 300f);

	public Vector2 PageOffset = new Vector2(5f, 20f);

	public string CurrentPageText => CurrentPage?.TabText;

	public UITabManager(UIControl target, bool tabStripVertical)
	{
		Target = target;
		TabStripVertical = tabStripVertical;
		if (!tabStripVertical)
		{
			TabStripPos = new Vector2(0f, 0f);
			TabStripSize = new Vector2(300f, 29f);
			PageOffset = new Vector2(0f, 40f);
		}
	}

	public void CreateTabStrip()
	{
		TabStrip = new UITabStrip();
		TabStrip.SetDesignSize(TabStripSize.X, TabStripSize.Y);
		TabStrip.SetDesignPosition(TabStripPos.X, TabStripPos.Y);
		TabStrip.Anchor = TabStripAnchor;
		TabStrip.IsVertical = TabStripVertical;
		TabStrip.TabButtonSpacing = TabButtonSpacing;
		TabStrip.TabButtonAutoSize = true;
		TabStrip.TabButtonTextShadow = true;
		TabStrip.AutoSizeForButtons = true;
		TabStrip.OnTabSelected += TabStrip_OnTabSelected;
		Target.Add(TabStrip);
	}

	public void ClearPages(bool updateTabs = true)
	{
		Pages.Clear();
		if (updateTabs)
		{
			UpdateTabs();
		}
	}

	public void AddPage(TPage page, bool updateTabs = true)
	{
		if (page != null)
		{
			Pages.Add(page);
			if (updateTabs)
			{
				UpdateTabs();
			}
		}
	}

	public void RemovePage(TPage page, bool updateTabs = true)
	{
		if (page != null)
		{
			Pages.Remove(page);
			if (updateTabs)
			{
				UpdateTabs();
			}
		}
	}

	public void SelectPage(TPage page)
	{
		if (CurrentPage == page)
		{
			return;
		}
		if (CurrentPage != null)
		{
			Target.Remove(CurrentPage);
		}
		CurrentPage = page;
		if (CurrentPage != null)
		{
			CurrentPage.SetDesignPosition(PageOffset.X, PageOffset.Y);
			Target.Add(CurrentPage);
		}
		if (TabStrip.CurrentTabButton?.Tag == page)
		{
			return;
		}
		foreach (UITabButton tabButton in TabStrip.TabButtons)
		{
			if (tabButton?.Tag == page)
			{
				TabStrip.SelectTab(tabButton, raiseEvent: false);
				break;
			}
		}
	}

	public void SelectPage(string tabText)
	{
		TPage val = FindPage(tabText);
		if (val != null)
		{
			SelectPage(val);
		}
	}

	public TPage FindPage(string tabText)
	{
		foreach (TPage page in Pages)
		{
			if (page?.TabText == tabText)
			{
				return page;
			}
		}
		return null;
	}

	public void UpdateTabs()
	{
		Pages.Sort((TPage a, TPage b) => a.TabOrder.CompareTo(b.TabOrder));
		TPage val = null;
		TPage val2 = TabStrip.CurrentTabButton?.Tag as TPage;
		UITabButton uITabButton = null;
		TabStrip.ClearButtons();
		foreach (TPage page in Pages)
		{
			if (page != null && page.Visible)
			{
				if (val == null)
				{
					val = page;
				}
				UITabButton uITabButton2 = TabStrip.AddButton(page.TabText);
				uITabButton2.Tag = page;
				if (page == val2)
				{
					uITabButton = uITabButton2;
				}
			}
		}
		if (uITabButton != null)
		{
			TabStrip.SelectTab(uITabButton);
			SelectPage(val2);
		}
		else
		{
			SelectPage(val);
		}
	}

	private void TabStrip_OnTabSelected(UIControl control)
	{
		SelectPage(control.Tag as TPage);
	}
}
