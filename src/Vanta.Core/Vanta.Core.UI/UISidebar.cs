using System;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UISidebar : UISizebox
{
	public UIControl Owner;

	public UIButton CloseButton;

	public UITabManager<UISidebarPage> TabManager;

	public float SidebarRightMargin;

	private bool NeedsAnchor = true;

	private bool InitAnchor = true;

	public string CurrentPage => TabManager.CurrentPageText;

	public float PageDesignWidth => DesignSize.X - 5f;

	public float PageDesignHeight => DesignSize.Y - TabManager.PageOffset.Y;

	public void InitSidebar(UIControl owner, bool closeButton = true, bool loadSizeState = true)
	{
		Owner = owner;
		Vector3 designSize = owner.DesignSize;
		SetDesignSize(310f, designSize.Y);
		SetDesignPosition(designSize.X - Size.X - SidebarRightMargin, 0f);
		Anchor = UIAnchor.Manual;
		MinimumSize.X = 200f;
		MaximumSize.X = 10000f;
		AllowedResizeDirs = UIAnchor.Left;
		HandleSizeLeft = 5f;
		HandleSizeRight = 5f;
		ClipMouse = false;
		Visible = false;
		DrawBacking = true;
		BackColour = new ColourF(0f, 0f, 0f, 0.2f);
		GradColourX = new ColourF(0f, 0f, 0f, 0.4f);
		if (closeButton)
		{
			CloseButton = new UIButton(UIIcons.CloseButton.Default, UITextureMode.DistanceField);
			CloseButton.Anchor = UIAnchor.Right | UIAnchor.Top;
			CloseButton.SetDesignPosition(DesignSize.X - 18f, 4f);
			CloseButton.OnClick += CloseButton_OnClick;
			Add(CloseButton);
		}
		TabManager = new UITabManager<UISidebarPage>(this, tabStripVertical: true);
		TabManager.TabStripPos = new Vector2(-29f, 25f);
		TabManager.CreateTabStrip();
		InitPages();
		TabManager.UpdateTabs();
		if (loadSizeState)
		{
			LoadSizeState("UI.Sidebar.Size", loadWidth: true, loadHeight: false);
		}
		SetDesignPosition(designSize.X - Size.X - SidebarRightMargin, 0f);
	}

	protected virtual void InitPages()
	{
	}

	public T AddPage<T>(T page, bool updateTabs = true) where T : UISidebarPage
	{
		TabManager.AddPage(page, updateTabs);
		return page;
	}

	public UISidebarPage AddPage(string tabText, int tabOrder, bool updateTabs = true)
	{
		UISidebarPage uISidebarPage = new UISidebarPage(this, tabText, tabOrder);
		TabManager.AddPage(uISidebarPage);
		return uISidebarPage;
	}

	public void RemovePage(UISidebarPage page, bool updateTabs = true)
	{
		TabManager.RemovePage(page, updateTabs);
	}

	public UISidebarPage FindPage(string tabText)
	{
		return TabManager.FindPage(tabText);
	}

	private void CloseButton_OnClick(UIControl control, int button)
	{
		SetVisible(visible: false);
	}

	public void SetVisible(bool visible)
	{
		if (Visible != visible)
		{
			Visible = visible;
			if (visible)
			{
				NeedsAnchor = InitAnchor;
				Owner.Add(this);
				NeedsAnchor = true;
				InitAnchor = false;
			}
			else
			{
				Owner.Remove(this);
			}
		}
	}

	public void ToggleVisible()
	{
		SetVisible(!Visible);
	}

	public void HideIfOnPage(string name)
	{
		if (!(TabManager.CurrentPage?.TabText != name))
		{
			SetVisible(visible: false);
		}
	}

	public void ShowPage(string name)
	{
		TabManager.SelectPage(name);
		SetVisible(visible: true);
	}

	public void TogglePage(string name)
	{
		if (Visible && TabManager.CurrentPage?.TabText == name)
		{
			SetVisible(visible: false);
		}
		else
		{
			ShowPage(name);
		}
	}

	public void ToggleFieldGroup(string page, UIFieldGroup group)
	{
		bool visible = group.Visible;
		bool num = (Visible & visible) && CurrentPage == page;
		ShowPage(page);
		if (num)
		{
			group.ToggleExpand();
		}
		if (!visible)
		{
			group.Visible = true;
			group.DoFlowLayout();
		}
	}

	public override void AnchorManually()
	{
		if (NeedsAnchor)
		{
			Vector3 position = Position;
			position.X = Parent.Size.X - Size.X - SidebarRightMargin;
			position.Y = MathF.Min(position.Y, MathF.Max(0f, Parent.Size.Y - Size.Y));
			SetPosition(position);
		}
	}

	public override void RenderThreadSync()
	{
		base.RenderThreadSync();
		UITabStrip tabStrip = TabManager.TabStrip;
		float x = tabStrip.Size.Y + tabStrip.Position.Y * 2f;
		float y = (TabManager.CurrentPage?.Flowbox?.Size.Y).GetValueOrDefault() + TabManager.PageOffset.Y;
		float y2 = MathF.Max(x, y);
		float y3 = MathF.Min((Parent?.Size.Y ?? 1080f) - Position.Y, y2);
		SetSize(new Vector3(Size.X, y3, Size.Z));
	}
}
