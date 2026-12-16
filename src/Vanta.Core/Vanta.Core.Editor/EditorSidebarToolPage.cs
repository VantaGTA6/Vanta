using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorSidebarToolPage : EditorSidebarPage
{
	private UIFieldGroup OptionsGroup;

	private UIText NoOptionsText;

	private UIControl CurrentOptionsUI;

	public EditorSidebarToolPage(EditorSidebar owner)
		: base(owner, "Tool", 2000)
	{
		NoOptionsText = new UIText("No available options");
		NoOptionsText.SetDesignSize(300f, 25f);
		NoOptionsText.TextOffset = new Vector2(5f, 0f);
		OptionsGroup = AddFieldGroup("ToolOptions", "Tool Options");
		OptionsGroup.AddFlow(NoOptionsText);
		LoadExpandStates();
	}

	public void ShowPlayerToolOptions(PlayerTool tool)
	{
		OptionsGroup?.SetTitleText(tool?.Name ?? "Tool Options");
		UIControl uIControl = tool?.OptionsUI;
		if (uIControl == CurrentOptionsUI)
		{
			return;
		}
		bool flag = tool?.ForceOptionsUI ?? false;
		CurrentOptionsUI = uIControl;
		OptionsGroup.ClearExpander();
		if (uIControl == null)
		{
			OptionsGroup.AddFlow(NoOptionsText);
			if (flag)
			{
				Sidebar.HideIfOnPage("Tool");
			}
		}
		else
		{
			OptionsGroup.AddFlow(CurrentOptionsUI);
			if (flag)
			{
				Sidebar.ShowPage("Tool");
			}
		}
	}
}
