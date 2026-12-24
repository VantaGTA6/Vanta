using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorSidebar : UISidebar
{
	public EditorUI EditorUI;

	public EditorScene Editor;

	public EditorSidebarItemPage ItemPage;

	public EditorSidebarToolPage ToolPage;

	public EditorSidebarSettingsPage SettingsPage;

	public EditorSidebarWorldPage WorldPage;

	public EditorSidebarViewPage ViewPage;

	public EditorSidebar(EditorUI owner)
	{
		EditorUI = owner;
		Editor = owner.Editor;
		InitSidebar(owner);
	}

	protected override void InitPages()
	{
		ItemPage = AddPage(new EditorSidebarItemPage(this), updateTabs: false);
		ToolPage = AddPage(new EditorSidebarToolPage(this), updateTabs: false);
		ViewPage = AddPage(new EditorSidebarViewPage(this), updateTabs: false);
		WorldPage = AddPage(new EditorSidebarWorldPage(this), updateTabs: false);
		SettingsPage = AddPage(new EditorSidebarSettingsPage(this), updateTabs: false);
	}

	public override void RenderThreadSync()
	{
		base.RenderThreadSync();
		if (UISidePanels.Fit(this, Editor.CurrentPlayer?.UI?.Mainbar, rightPanelKeeps: true))
			AnchorManually();
	}

	public void ToggleSettings()
	{
		TogglePage("Settings");
	}

	public void ToggleItemPanel()
	{
		TogglePage("Item");
	}
}
