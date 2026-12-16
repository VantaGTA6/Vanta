namespace Vanta.Core.UI;

public class UISidebarPage : UIExpanderContainer, UITabPage
{
	public UISidebar Sidebar;

	public string TabText { get; set; }

	public int TabOrder { get; set; }

	public UISidebarPage(UISidebar sidebar, string tabText, int tabOrder)
		: base(sidebar.PageDesignWidth, sidebar.PageDesignHeight)
	{
		Sidebar = sidebar;
		TabText = tabText;
		TabOrder = tabOrder;
	}

	public void LoadExpandStates()
	{
		LoadExpandStates("UI.Sidebar." + TabText.Replace(" ", "") + "ExpandStates");
	}

	public void AddFieldGroup(UIFieldGroup group)
	{
		AddExpander(group);
	}

	public UIFieldGroup AddFieldGroup(string id, string title)
	{
		UIFieldGroup uIFieldGroup = new UIFieldGroup(id, title);
		AddFieldGroup(uIFieldGroup);
		return uIFieldGroup;
	}
}
